using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

using AttributesLib.API;
using AttributesLib.Behaviors;
using AttributesLib.Definitions;
using AttributesLib.PlayerStats;
using AttributesLib.Stacking;
using AttributesLib.Transfers;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace AttributesLib.Lifecycle
{
    internal static class PotteryQualityHooks
    {
        private const string PRESERVATION = "attributeslib:pottery-food-preservation";
        private const string HEAT_RATE = "attributeslib:pottery-heat-rate";
        private const string SOURCE = "attributeslib:pottery-source";
        private const float MAX_BONUS = 9f;

        private enum Ceramic
        {
            Other, Crock, Vessel, CookingPot, Crucible
        }

        internal static void RecordClayformingBonus(BlockEntityClayForm form, ItemStack output, IPlayer? player)
        {
            if (form.Api?.Side != EnumAppSide.Server || player?.Entity?.Stats is not { } stats ||
                output.Collectible.Code?.Path.EndsWith("-raw", StringComparison.Ordinal) != true ||
                !GameHooks.TryGet(form.Api, out AttributesAPI? attributes) || attributes is null)
            {
                return;
            }

            Ceramic kind = GetCeramic(output.Collectible);
            if (kind == Ceramic.Other)
            {
                return;
            }

            bool preservation = kind is Ceramic.Vessel or Ceramic.Crock;
            string code = preservation ? PRESERVATION : HEAT_RATE;
            string stat = preservation ? PlayerStatCodes.POTTERY_FOOD_PRESERVATION : PlayerStatCodes.POTTERY_HEAT_RATE;
            float change = PlayerStatHooks.ReadStat(stats, stat) - 1f;
            // Keep the stored magnitude compatible with pottery made before the stat became negative.
            float bonus = preservation ? Math.Clamp(Math.Abs(change), 0f, 1f) : Math.Clamp(change, 0f, MAX_BONUS);
            if (bonus == 0f || !attributes.Registry.TryGet(code, out AttributeDefinition<float>? definition) || definition is null)
            {
                return;
            }

            IAttributeStore store = attributes.GetStore(output);
            store.Set(definition, bonus);
            if (player.Entity.WatchedAttributes.GetString("characterClass") is { Length: > 0 } classCode &&
                attributes.Registry.TryGet(SOURCE, out AttributeDefinition<string>? source) && source is not null)
            {
                store.Set(source, "game:characterclass-" + classCode);
            }
        }

        internal static float GetHeatRate(ICoreAPI? api, ItemStack? stack)
        {
            return stack is not null && (GetCeramic(stack.Collectible) is Ceramic.CookingPot or Ceramic.Crucible) &&
                AttributeStackingService.HasData(stack) && GameHooks.TryGet(api, out AttributesAPI? attributes) && attributes is not null
                ? 1f + GetBonus(attributes, attributes.GetStore(stack), HEAT_RATE)
                : 1f;
        }

        internal static void TransferReplacedStack(IWorldAccessor? world, ItemStack? oldStack, ItemSlot? slot)
        {
            if (slot?.Itemstack is { } output && CopyItemQuality(world, oldStack, output))
            {
                slot.MarkDirty();
            }
        }

        internal static bool CopyItemQuality(IWorldAccessor? world, ItemStack? oldStack, ItemStack newStack)
        {
            if (oldStack is not null && !ReferenceEquals(oldStack, newStack) &&
                AttributeStackingService.HasData(oldStack) && GameHooks.TryGet(world, out AttributesAPI? attributes) && attributes is not null)
            {
                Ceramic kind = GetCeramic(oldStack.Collectible);
                return kind != Ceramic.Other && GetCeramic(newStack.Collectible) == kind &&
                    TransferQuality(attributes, attributes.GetStore(oldStack), attributes.GetStore(newStack), AttributeTransferKind.Processing, kind);
            }

            return false;
        }

        private static Ceramic GetCeramic(CollectibleObject? collectible)
        {
            if (collectible is not Block { Code: { Domain: "game" } code })
            {
                return Ceramic.Other;
            }

            string path = code.Path;
            if (path.StartsWith("crock-", StringComparison.Ordinal))
            {
                return Ceramic.Crock;
            }

            if (path.StartsWith("storagevessel-", StringComparison.Ordinal))
            {
                return Ceramic.Vessel;
            }

            if (path.StartsWith("claypot-", StringComparison.Ordinal) || path.StartsWith("dirtyclaypot-", StringComparison.Ordinal))
            {
                return Ceramic.CookingPot;
            }

            return path.StartsWith("crucible-", StringComparison.Ordinal) ? Ceramic.Crucible : Ceramic.Other;
        }

        private static float GetBonus(AttributesAPI attributes, IAttributeStore store, string code)
        {
            if (attributes.Registry.TryGet(code, out AttributeDefinition<float>? definition) && definition is not null)
            {
                float bonus = store.Get(definition);
                if (float.IsFinite(bonus))
                {
                    return Math.Clamp(bonus, 0f, MAX_BONUS);
                }
            }

            return 0f;
        }

        private static float GetPerishRate(AttributesAPI attributes, IAttributeStore store) => 1f - Math.Clamp(GetBonus(attributes, store, PRESERVATION), 0f, 1f);

        private static float GetPlacedPerishRate(BlockEntity? container) => container?.GetBehavior<BlockEntityAttributeBehavior>() is not null && GameHooks.TryGet(container.Api, out AttributesAPI? attributes) && attributes is not null ? GetPerishRate(attributes, attributes.GetStore(container)) : 1f;

        private static bool TransferQuality(AttributesAPI attributes, IAttributeStore from, IAttributeStore to, AttributeTransferKind transfer, Ceramic kind)
        {
            string code = kind is Ceramic.Vessel or Ceramic.Crock ? PRESERVATION : HEAT_RATE;
            if (!attributes.Registry.TryGet(code, out AttributeDefinition<float>? quality) || quality is null || GetBonus(attributes, from, code) <= 0f)
            {
                return false;
            }

            AttributeTransferContext context = new([new(from)], to, transfer);
            attributes.Transfers.Transfer(quality, context);
            if (attributes.Registry.TryGet(SOURCE, out AttributeDefinition<string>? source) && source is not null)
            {
                attributes.Transfers.Transfer(source, context);
            }
            return true;
        }

        internal static void TransferPlacement(BlockEntity entity, ItemStack? stack)
        {
            Ceramic kind = GetCeramic(entity.Block);
            if ((kind is Ceramic.Vessel or Ceramic.Crock) && stack is not null && GetCeramic(stack.Collectible) == kind &&
                entity.Api?.Side == EnumAppSide.Server && AttributeStackingService.HasData(stack) &&
                entity.GetBehavior<BlockEntityAttributeBehavior>() is not null &&
                GameHooks.TryGet(entity.Api, out AttributesAPI? attributes) && attributes is not null)
            {
                TransferQuality(attributes, attributes.GetStore(stack), attributes.GetStore(entity), AttributeTransferKind.Placement, kind);
            }
        }

        internal static void TransferPickup(IWorldAccessor world, BlockPos position, ItemStack? output)
        {
            Ceramic kind = GetCeramic(output?.Collectible);
            if ((kind is Ceramic.Vessel or Ceramic.Crock) && output is not null &&
                GameHooks.TryGet(world, out AttributesAPI? attributes) && attributes is not null &&
                world.BlockAccessor.GetBlockEntity(position) is { } entity && GetCeramic(entity.Block) == kind &&
                entity.GetBehavior<BlockEntityAttributeBehavior>() is not null)
            {
                TransferQuality(attributes, attributes.GetStore(entity), attributes.GetStore(output), AttributeTransferKind.Breaking, kind);
            }
        }

        [HarmonyPatch(typeof(BlockEntityGenericTypedContainer), "InitInventory")]
        internal static class VesselInventoryPatch
        {
            private static readonly ConditionalWeakTable<InventoryBase, VesselRate> _rates = [];


            private static void Postfix(BlockEntityGenericTypedContainer __instance, Block __0)
            {
                if (GetCeramic(__0) == Ceramic.Vessel && __instance.Inventory is { } inventory)
                {
                    // InitInventory can run again during reload. A single rate handler belongs to each current inventory.
                    VesselRate handler = _rates.GetValue(inventory, _ => new VesselRate(__instance));
                    inventory.OnAcquireTransitionSpeed -= handler.GetMultiplier;
                    inventory.OnAcquireTransitionSpeed += handler.GetMultiplier;
                }
            }

            private sealed class VesselRate
            {
                private readonly BlockEntityGenericTypedContainer _vessel;

                internal VesselRate(BlockEntityGenericTypedContainer vessel) => _vessel = vessel;

                internal float GetMultiplier(EnumTransitionType type, ItemStack stack, float current) => type == EnumTransitionType.Perish ? GetPlacedPerishRate(_vessel) : 1f;
            }
        }

        [HarmonyPatch(typeof(BlockEntityContainer), nameof(BlockEntityContainer.GetBlockInfo))]
        internal static class VesselPerishTooltipPatch
        {
            internal static List<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> body = [.. instructions];
                MethodInfo getPerishRate = AccessTools.Method(typeof(InWorldContainer), nameof(InWorldContainer.GetPerishRate));
                int call = body.FindIndex(instruction => instruction.Calls(getPerishRate));
                if (call < 0 || body.FindLastIndex(instruction => instruction.Calls(getPerishRate)) != call)
                {
                    throw new InvalidOperationException("Could not find the native container perish rate.");
                }

                body.InsertRange(call + 1,
                [
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Call, AccessTools.Method(typeof(VesselPerishTooltipPatch), nameof(ScalePerishRate)))
                ]);
                return body;
            }

            private static float ScalePerishRate(float rate, BlockEntityContainer container)
                => GetCeramic(container.Block) == Ceramic.Vessel ? rate * GetPlacedPerishRate(container) : rate;
        }

        [HarmonyPatch(typeof(BlockCookedContainerBase), nameof(BlockCookedContainerBase.GetContainedInfo))]
        internal static class CrockContainedInfoPatch
        {
            internal static void Postfix(BlockCookedContainerBase __instance, ItemSlot __0, ICoreAPI ___api, ref string __result)
            {
                if (__instance is BlockCrock && ___api?.Side == EnumAppSide.Client && __0.Itemstack is { } crock &&
                    AttributeStackingService.HasData(crock) && GameHooks.TryGet(___api, out AttributesAPI? attributes) && attributes is not null)
                {
                    __result = DisplayHooks.Append(__result, attributes.HoverDisplays.GetHoverText(true, false, attributes.GetStore(crock)));
                }
            }
        }

        [HarmonyPatch(typeof(BlockCrock), "GetContainingTransitionModifierContained")]
        internal static class ContainedCrockRatePatch
        {
            private static void Postfix(IWorldAccessor __0, ItemSlot __1, EnumTransitionType __2, ref float __result)
            {
                if (__2 == EnumTransitionType.Perish && __1?.Itemstack is { } crock && AttributeStackingService.HasData(crock) &&
                    GameHooks.TryGet(__0, out AttributesAPI? attributes) && attributes is not null)
                {
                    __result *= GetPerishRate(attributes, attributes.GetStore(crock));
                }
            }
        }

        [HarmonyPatch(typeof(BlockCrock), "GetContainingTransitionModifierPlaced")]
        internal static class PlacedCrockRatePatch
        {
            private static void Postfix(IWorldAccessor __0, BlockPos __1, EnumTransitionType __2, ref float __result)
            {
                if (__2 == EnumTransitionType.Perish && __0.BlockAccessor.GetBlockEntity(__1) is BlockEntityCrock crock)
                {
                    __result *= GetPlacedPerishRate(crock);
                }
            }
        }

        [HarmonyPatch(typeof(BlockEntityCrock), nameof(BlockEntityCrock.OnBlockPlaced))]
        internal static class CrockPlacementPatch
        {
            private static void Postfix(BlockEntityCrock __instance, ItemStack? __0) => TransferPlacement(__instance, __0);
        }

        [HarmonyPatch(typeof(BlockCrock), nameof(BlockCrock.OnPickBlock))]
        internal static class CrockPickupPatch
        {
            private static void Postfix(IWorldAccessor __0, BlockPos __1, ItemStack? __result) => TransferPickup(__0, __1, __result);
        }
    }
}

