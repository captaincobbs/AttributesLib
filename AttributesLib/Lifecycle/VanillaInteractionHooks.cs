using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

using AttributesLib.Interactions;
using AttributesLib.Requirements;

using HarmonyLib;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace AttributesLib.Lifecycle
{
    internal static class VanillaInteractionHooks
    {
        internal const string BLOCK_TRIGGER = "attributeslib:block-interact";
        internal const string ITEM_BLOCK_TRIGGER = "attributeslib:item-on-block";
        internal const string ITEM_TRIGGER = "attributeslib:item-interact";
        internal const string ENTITY_TRIGGER = "attributeslib:entity-interact";
        internal const string ITEM_ENTITY_TRIGGER = "attributeslib:item-on-entity";
        internal const string ITEM_ITEM_TRIGGER = "attributeslib:item-on-item";

        internal static bool IsEnabled(CollectibleObject? collectible, string trigger) => HasMarker(collectible?.Attributes?.Token, trigger);

        internal static bool HasMarker(JToken? attributes, string trigger) => attributes is JObject properties && properties["attributeslibInteractions"] is JArray triggers && triggers.Any(entry => entry.Type == JTokenType.String && string.Equals(entry.Value<string>(), trigger, StringComparison.Ordinal));

        private static bool HasClientTrigger(IWorldAccessor? world, CollectibleObject collectible, string trigger) => world?.Side == EnumAppSide.Client && IsEnabled(collectible, trigger) && GameHooks.TryGet(world, out AttributesAPI? attributes) && attributes is not null && attributes.InteractionRegistry.GetForTrigger(trigger).Count > 0;

        private static bool Dispatch(IWorldAccessor world, IPlayer player, ItemSlot? held,
            BlockSelection? selection, string trigger, EntitySelection? entitySelection = null, ItemSlot? targetItem = null)
        {
            if (world.Side != EnumAppSide.Server || !GameHooks.TryGet(world, out AttributesAPI? attributes) || attributes is null || attributes.InteractionRegistry.GetForTrigger(trigger).Count == 0)
            {
                return false;
            }

            if (selection is not null && (selection.Position is null || world.Claims?.TryAccess(player, selection.Position, EnumBlockAccessFlags.Use) != true))
            {
                return false;
            }

            if (entitySelection is not null && (entitySelection.Entity is not { } target || ReferenceEquals(target, player.Entity) || !ReferenceEquals(target.World, world) || target.Pos.Dimension != player.Entity.Pos.Dimension || world.Claims?.TryAccess(player, target.Pos.AsBlockPos, EnumBlockAccessFlags.Use) != true))
            {
                return false;
            }

            AttributeInteractionContext context;
            try
            {
                Block? selectedBlock = null;
                if (selection?.Position is { } selectedPosition)
                {
                    if (world.BlockAccessor.GetChunkAtBlockPos(selectedPosition) is null)
                    {
                        return false;
                    }

                    selectedBlock = world.BlockAccessor.GetBlock(selectedPosition);
                    if (selectedBlock.BlockId == 0)
                    {
                        return false;
                    }
                }

                AttributeRequirementContext requirements = new(player.Entity)
                {
                    HeldItem = held,
                    TargetItem = targetItem,
                    Block = selectedBlock,
                    TargetEntity = entitySelection?.Entity
                };
                requirements.AddStore("actor", attributes.GetStore(player.Entity));
                requirements.AddCharacter("actor", attributes.GetCharacterStore(player.Entity));
                if (held?.Itemstack is not null)
                {
                    requirements.AddStore("heldItem", attributes.GetStore(held));
                }

                if (selection?.Position is { } position)
                {
                    requirements.AddStore("block", attributes.GetStore(position));
                    BlockEntity blockEntity = world.BlockAccessor.GetBlockEntity(position);
                    if (blockEntity?.GetBehavior<Behaviors.BlockEntityAttributeBehavior>() is not null)
                    {
                        requirements.AddStore("blockEntity", attributes.GetStore(blockEntity));
                    }
                }

                if (entitySelection?.Entity is { } targetEntity)
                {
                    requirements.AddStore("targetEntity", attributes.GetStore(targetEntity));
                    if (targetEntity.Stats is not null)
                    {
                        requirements.AddCharacter("targetEntity", attributes.GetCharacterStore(targetEntity));
                    }
                }

                if (targetItem?.Itemstack is not null)
                {
                    requirements.AddStore("targetItem", attributes.GetStore(targetItem));
                }

                context = new AttributeInteractionContext(requirements)
                {
                    HeldItem = held,
                    BlockSelection = selection,
                    EntitySelection = entitySelection,
                    TargetItem = targetItem
                };
            }
            catch (Exception exception)
            {
                world.Logger.Warning($"AttributesLib: interaction context '{trigger}' failed: {exception.Message}");
                return false;
            }

            try
            {
                return attributes.Interactions.TryExecuteFirst(trigger, context) == AttributeInteractionResult.Executed;
            }
            catch (Exception exception)
            {
                world.Logger.Warning($"AttributesLib: interaction '{trigger}' failed: {exception.Message}");
                // An action might already have mutated state. Do not run another vanilla action.
                return true;
            }
        }

        [HarmonyPatch(typeof(Block), nameof(Block.OnBlockInteractStart))]
        internal static class BlockPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(Block __instance, IWorldAccessor __0, IPlayer __1, BlockSelection __2, ref bool __result)
            {
                if (__1 is null || __2?.Position is null || !IsEnabled(__instance, BLOCK_TRIGGER) || __0.BlockAccessor.GetBlock(__2.Position).BlockId != __instance.BlockId || !Dispatch(__0, __1, __1.InventoryManager?.ActiveHotbarSlot, __2, BLOCK_TRIGGER))
                {
                    return true;
                }

                __result = true;
                return false;
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(Block __instance, IWorldAccessor __0, IPlayer __1, BlockSelection __2, ref bool __result)
            {
                if (!__result && __1 is not null && __2 is not null && HasClientTrigger(__0, __instance, BLOCK_TRIGGER))
                {
                    __result = true;
                }
            }
        }

        [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.OnHeldInteractStart))]
        internal static class HeldPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(CollectibleObject __instance, ItemSlot __0, EntityAgent __1, BlockSelection? __2, EntitySelection? __3, bool __4, ref EnumHandHandling __5)
            {
                if (__1 is not EntityPlayer actor || actor.Player is not IPlayer player || __0?.Itemstack is null || !ReferenceEquals(__0.Itemstack.Collectible, __instance) || __5 != EnumHandHandling.NotHandled || !__4 || !ReferenceEquals(__0, player.InventoryManager?.ActiveHotbarSlot))
                {
                    return true;
                }

                string trigger = SelectHeldTrigger(__2, __3);
                if (!IsEnabled(__instance, trigger) || !Dispatch(actor.World, player, __0, __3 is null ? __2 : null, trigger, __3))
                {
                    return true;
                }

                __5 = EnumHandHandling.PreventDefault;
                return false;
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(CollectibleObject __instance, ItemSlot __0, EntityAgent __1, BlockSelection? __2, EntitySelection? __3, bool __4, ref EnumHandHandling __5)
            {
                if (__1 is EntityPlayer actor && actor.Player is IPlayer player && __4 && __0?.Itemstack is not null && ReferenceEquals(__0, player.InventoryManager?.ActiveHotbarSlot) && __5 == EnumHandHandling.NotHandled && HasClientTrigger(actor.World, __instance, SelectHeldTrigger(__2, __3)))
                {
                    // Notify the server even when the opted-in vanilla item has no interaction.
                    __5 = EnumHandHandling.Handled;
                }
            }
        }
        internal static string SelectHeldTrigger(BlockSelection? block, EntitySelection? entity) => entity is not null ? ITEM_ENTITY_TRIGGER : block is not null ? ITEM_BLOCK_TRIGGER : ITEM_TRIGGER;

        private static bool DispatchEntity(Entity target, EntityAgent actor, ItemSlot held, Vec3d hitPosition, EnumInteractMode mode)
        {
            return mode == EnumInteractMode.Interact && actor is EntityPlayer playerEntity &&
                playerEntity.Player is IPlayer player && HasMarker(target.Properties?.Attributes?.Token, ENTITY_TRIGGER) && ((held is null || ReferenceEquals(held, player.InventoryManager?.ActiveHotbarSlot)) && Dispatch(actor.World, player, held, null, ENTITY_TRIGGER, new EntitySelection { Entity = target, HitPosition = hitPosition }));
        }

        [HarmonyPatch(typeof(Entity), nameof(Entity.OnInteract))]
        internal static class EntityPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(Entity __instance, EntityAgent __0, ItemSlot __1, Vec3d __2, EnumInteractMode __3) => !DispatchEntity(__instance, __0, __1, __2, __3);
        }

        [HarmonyPatch(typeof(EntityAgent), nameof(EntityAgent.OnInteract))]
        internal static class EntityAgentPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(EntityAgent __instance, EntityAgent __0, ItemSlot __1, Vec3d __2, EnumInteractMode __3) => !DispatchEntity(__instance, __0, __1, __2, __3);
        }

        internal static bool IsInventoryGesture(EnumMouseButton button, EnumModifierKey modifiers) => button == EnumMouseButton.Right && modifiers == EnumModifierKey.CTRL;

        internal static bool IsInventoryInteraction(ItemSlot target, ItemSlot source, ItemStackMoveOperation operation)
        {
            if (operation?.ActingPlayer is not IPlayer player || !IsInventoryGesture(operation.MouseButton, operation.Modifiers) || target?.Itemstack is null || source?.Itemstack is null || ReferenceEquals(target, source) || !IsEnabled(source.Itemstack.Collectible, ITEM_ITEM_TRIGGER))
            {
                return false;
            }

            IPlayerInventoryManager? manager = player.InventoryManager;
            InventoryBase? inventory = target.Inventory;
            return manager is not null && inventory is not null && ReferenceEquals(source, manager.MouseItemSlot) && (ReferenceEquals(inventory, manager.GetOwnInventory("hotbar")) || ReferenceEquals(inventory, manager.GetOwnInventory("backpack"))) && !inventory.TakeLocked && !inventory.PutLocked && target.CanTake() && source.CanTake() && inventory.GetSlotId(target) >= 0;
        }

        [HarmonyPatch(typeof(ItemSlot), nameof(ItemSlot.ActivateSlot))]
        internal static class InventoryPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(ItemSlot __instance, ItemSlot __0, ref ItemStackMoveOperation __1, out bool __state)
            {
                __state = false;
                if (!IsInventoryInteraction(__instance, __0, __1))
                {
                    return true;
                }

                if (__1.World.Side != EnumAppSide.Server)
                {
                    // Let the client predict the move while the server decides and synchronizes the result.
                    return true;
                }

                __state = true;
                if (!Dispatch(__1.World, __1.ActingPlayer, __0, null, ITEM_ITEM_TRIGGER, targetItem: __instance))
                {
                    return true;
                }

                __1.MovedQuantity = 0;
                return false;
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(ItemSlot __instance, ItemSlot __0, bool __state)
            {
                if (__state)
                {
                    __instance.MarkDirty();
                    __0.MarkDirty();
                }
            }
        }
    }
}