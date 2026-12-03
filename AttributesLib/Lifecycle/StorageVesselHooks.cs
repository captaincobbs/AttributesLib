using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

using AttributesLib.API;
using AttributesLib.Behaviors;
using AttributesLib.Definitions;
using AttributesLib.PlayerStats;
using AttributesLib.Transfers;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace AttributesLib.Lifecycle
{
    internal static class StorageVesselHooks
    {
        private const string SLOTS_CODE = "attributeslib:storage-vessel-extra-slots";
        private const string SOURCE_CODE = "attributeslib:storage-vessel-source";
        private const int MAX_EXTRA_SLOTS = 64;
        private static readonly AccessTools.FieldRef<BlockEntityGenericTypedContainer, int> _baseCapacity =
            AccessTools.FieldRefAccess<BlockEntityGenericTypedContainer, int>("quantitySlots");

        private static bool IsVessel(CollectibleObject? collectible, string suffix)
        {
            return collectible is Block { Code: { Domain: "game" } code } &&
            code.Path.StartsWith("storagevessel-", StringComparison.Ordinal) &&
            code.Path.EndsWith(suffix, StringComparison.Ordinal);
        }

        internal static void RecordClayformingBonus(BlockEntityClayForm form, ItemStack output, IPlayer? player)
        {
            if (form.Api?.Side != EnumAppSide.Server || !IsVessel(output.Collectible, "-raw") || player?.Entity?.Stats is not { } stats ||
                !GameHooks.TryGet(form.Api, out AttributesAPI? attributes) || attributes is null ||
                !attributes.Registry.TryGet(SLOTS_CODE, out AttributeDefinition<int>? slots) || slots is null)
            {
                return;
            }

            float bonus = stats.GetBlended(PlayerStatCodes.STORAGE_VESSEL_EXTRA_SLOTS) - 1f;
            int extraSlots = float.IsFinite(bonus) ? (int)Math.Clamp(bonus, 0f, MAX_EXTRA_SLOTS) : 0;
            if (extraSlots == 0)
            {
                return;
            }

            IAttributeStore store = attributes.GetStore(output);
            store.Set(slots, extraSlots);
            string? classCode = player.Entity.WatchedAttributes.GetString("characterClass");
            if (!string.IsNullOrWhiteSpace(classCode) &&
                attributes.Registry.TryGet(SOURCE_CODE, out AttributeDefinition<string>? source) && source is not null)
            {
                store.Set(source, "game:characterclass-" + classCode);
            }
        }

        private static int ReadExtraSlots(AttributesAPI attributes, IAttributeStore store) =>
            attributes.Registry.TryGet(SLOTS_CODE, out AttributeDefinition<int>? slots) && slots is not null
                ? Math.Clamp(store.Get(slots), 0, MAX_EXTRA_SLOTS)
                : 0;

        private static void TransferBonus(AttributesAPI attributes, IAttributeStore from, IAttributeStore to, AttributeTransferKind kind)
        {
            AttributeTransferContext context = new([new(from)], to, kind);
            if (attributes.Registry.TryGet(SLOTS_CODE, out AttributeDefinition<int>? slots) && slots is not null)
            {
                attributes.Transfers.Transfer(slots, context);
            }

            if (attributes.Registry.TryGet(SOURCE_CODE, out AttributeDefinition<string>? source) && source is not null)
            {
                attributes.Transfers.Transfer(source, context);
            }
        }

        private static void EnsureCapacity(BlockEntityGenericTypedContainer vessel, int extraSlots)
        {
            if (extraSlots > 0 && vessel.Inventory is InventoryGeneric inventory && _baseCapacity(vessel) > 0)
            {
                inventory.AddSlots(Math.Max(0, _baseCapacity(vessel) + extraSlots - inventory.Count));
            }
        }

        [HarmonyPatch(typeof(BlockEntityGenericTypedContainer), nameof(BlockEntityGenericTypedContainer.OnBlockPlaced))]
        internal static class PlacementPatch
        {
            private static void Postfix(BlockEntityGenericTypedContainer __instance, ItemStack? __0)
            {
                if (__0 is null || !IsVessel(__instance.Block, "-fired") ||
                    __instance.GetBehavior<BlockEntityAttributeBehavior>() is null ||
                    !GameHooks.TryGet(__instance.Api, out AttributesAPI? attributes) || attributes is null)
                {
                    return;
                }

                IAttributeStore item = attributes.GetStore(__0);
                int extraSlots = ReadExtraSlots(attributes, item);
                EnsureCapacity(__instance, extraSlots);
                PotteryQualityHooks.TransferPlacement(__instance, __0);
                if (extraSlots > 0 && __instance.Api.Side == EnumAppSide.Server)
                {
                    TransferBonus(attributes, item, attributes.GetStore(__instance), AttributeTransferKind.Placement);
                }
            }
        }

        [HarmonyPatch(typeof(BlockEntityGenericTypedContainer), nameof(BlockEntityGenericTypedContainer.FromTreeAttributes))]
        internal static class LoadPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> body = [.. instructions];
                MethodInfo loadInventory = AccessTools.DeclaredMethod(typeof(BlockEntityContainer), nameof(BlockEntityContainer.FromTreeAttributes));
                int index = body.FindIndex(instruction => instruction.Calls(loadInventory));
                PlayerStatPatchUtilities.RequireMatches(body.FindAll(instruction => instruction.Calls(loadInventory)).Count, 1, "storage vessel inventory load");

                // The base call loads contents into the allocated slots.
                CodeInstruction loadVessel = new(OpCodes.Ldarg_0);
                loadVessel.labels.AddRange(body[index].labels);
                body[index].labels.Clear();
                body.InsertRange(index,
                [
                    loadVessel,
                    new(OpCodes.Ldarg_1),
                    new(OpCodes.Ldarg_2),
                    new(OpCodes.Call, AccessTools.Method(typeof(LoadPatch), nameof(BeforeLoadInventory)))
                ]);
                return body;
            }

            private static void BeforeLoadInventory(BlockEntityGenericTypedContainer vessel, ITreeAttribute tree, IWorldAccessor world)
            {
                if (!GameHooks.TryGet(world.Api, out AttributesAPI? attributes) || attributes is null ||
                    attributes.GetSavedBlockEntityStore(tree) is not { } store)
                {
                    return;
                }

                Block? block = vessel.Block;
                if (block is null && tree.GetString("forBlockCode") is { Length: > 0 } savedCode)
                {
                    block = world.GetBlock(new AssetLocation(savedCode));
                }

                if (IsVessel(block, "-fired"))
                {
                    EnsureCapacity(vessel, ReadExtraSlots(attributes, store));
                }
            }
        }

        [HarmonyPatch(typeof(BlockGenericTypedContainer), nameof(BlockGenericTypedContainer.OnPickBlock))]
        internal static class PickupPatch
        {
            private static void Postfix(BlockGenericTypedContainer __instance, IWorldAccessor __0, BlockPos __1, ItemStack? __result)
            {
                if (__result is null || !IsVessel(__instance, "-fired") ||
                    !GameHooks.TryGet(__0, out AttributesAPI? attributes) || attributes is null ||
                    __0.BlockAccessor.GetBlockEntity(__1) is not { } vessel ||
                    vessel.GetBehavior<BlockEntityAttributeBehavior>() is null)
                {
                    return;
                }

                IAttributeStore placed = attributes.GetStore(vessel);
                PotteryQualityHooks.TransferPickup(__0, __1, __result);
                if (ReadExtraSlots(attributes, placed) > 0)
                {
                    TransferBonus(attributes, placed, attributes.GetStore(__result), AttributeTransferKind.Breaking);
                }
            }
        }

        [HarmonyPatch(typeof(BlockGenericTypedContainer), nameof(BlockGenericTypedContainer.GetHeldItemInfo))]
        internal static class TooltipPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> body = [.. instructions];
                int label = body.FindIndex(instruction => instruction.opcode == OpCodes.Ldstr && Equals(instruction.operand, "Storage Slots: {0}"));
                if (label < 3 || body[label - 3].opcode != OpCodes.Stloc_1)
                {
                    throw new InvalidOperationException("Could not find the vanilla storage slot count.");
                }

                int storeTotal = label - 3;
                CodeInstruction loadItem = new(OpCodes.Ldarg_1);
                loadItem.labels.AddRange(body[storeTotal].labels);
                body[storeTotal].labels.Clear();
                body.InsertRange(storeTotal,
                [
                    loadItem,
                    new(OpCodes.Ldarg_3),
                    new(OpCodes.Call, AccessTools.Method(typeof(TooltipPatch), nameof(GetTotalSlots)))
                ]);
                return body;
            }

            private static int? GetTotalSlots(int? baseSlots, ItemSlot slot, IWorldAccessor world)
            {
                if (baseSlots is > 0 && slot.Itemstack is { } item && IsVessel(item.Collectible, "-fired") &&
                    GameHooks.TryGet(world, out AttributesAPI? attributes) && attributes is not null)
                {
                    return baseSlots + ReadExtraSlots(attributes, attributes.GetStore(item));
                }

                return baseSlots;
            }
        }
    }
}
