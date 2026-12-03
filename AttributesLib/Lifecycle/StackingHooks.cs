using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using AttributesLib.Stacking;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Lifecycle
{
    internal static class StackingHooks
    {
        // Only active during vanilla's merge-quantity query, not arbitrary stack equality.
        [ThreadStatic] private static Comparison? _comparison;
        private const int MAXIMUM_PLANNED_QUANTITY = 256;
        [ThreadStatic] private static int _queryDepth;
        private static readonly ConcurrentDictionary<Type, bool> _vanillaMerge = new();

        private static bool UsesVanillaMerge(CollectibleObject collectible) => _vanillaMerge.GetOrAdd(collectible.GetType(), type => type.GetMethod(nameof(CollectibleObject.TryMergeStacks), [typeof(ItemStackMergeOperation)])?.DeclaringType == typeof(CollectibleObject));

        [HarmonyPatch]
        internal static class QueryScopePatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ItemSlot), nameof(ItemSlot.CanTakeFrom));
                yield return AccessTools.Method(typeof(ItemSlot), "ActivateSlotLeftClick");
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(out int? __state)
            {
                __state = _queryDepth;
                _queryDepth++;
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static Exception? Finalizer(Exception? __exception, int? __state)
            {
                if (__state.HasValue)
                {
                    _queryDepth = __state.Value;
                }
                return __exception;
            }
        }

        internal sealed record Comparison(ItemStack Sink, ItemStack Source);

        [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.GetMergableQuantity))]
        internal static class QuantityPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(CollectibleObject __instance, ItemStack __0, ItemStack __1, ICoreAPI ___api, ref int __result, out Comparison? __state)
            {
                __state = _comparison;
                _comparison = null;
                if (_queryDepth == 0 || !AttributeStackingService.HasData(__0) && !AttributeStackingService.HasData(__1) || !UsesVanillaMerge(__instance) || !GameHooks.TryGet(___api, out AttributesAPI? attributes) || attributes is null)
                {
                    return true;
                }

                int quantity = __0 is null || __1 is null ? 0 : Math.Min(__1.StackSize, __instance.MaxStackSize - __0.StackSize);
                if (quantity <= 0 || !attributes.Stacking.TryPlan(__0!, __1!, quantity, out _))
                {
                    __result = 0;
                    return false;
                }

                _comparison = new(__0!, __1!);
                return true;
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static Exception? Finalizer(Exception? __exception, Comparison? __state)
            {
                _comparison = __state;
                return __exception;
            }
        }

        [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.Equals), [typeof(ItemStack), typeof(ItemStack), typeof(string[])])]
        internal static class EqualityPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(ItemStack __0, ItemStack __1, ref string[] __2)
            {
                if (_comparison is not { } scope || !ReferenceEquals(scope.Sink, __0) || !ReferenceEquals(scope.Source, __1))
                {
                    return;
                }

                string[] existing = __2 ?? [];
                if (Array.IndexOf(existing, AttributeStackingPlan.ROOT_KEY) >= 0)
                {
                    return;
                }

                // Do not change GlobalConstants.IgnoredStackAttributes or any actual stack.
                string[] ignored = new string[existing.Length + 1];
                Array.Copy(existing, ignored, existing.Length);
                ignored[^1] = AttributeStackingPlan.ROOT_KEY;
                __2 = ignored;
            }
        }

        [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.TryMergeStacks))]
        internal static class MergeQueryScopePatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(out int? __state)
            {
                __state = _queryDepth;
                _queryDepth++;
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static Exception? Finalizer(Exception? __exception, int? __state)
            {
                if (__state.HasValue)
                {
                    _queryDepth = __state.Value;
                }
                return __exception;
            }
        }

        internal sealed record MergeState(ItemStack Destination, int DestinationQuantity, int SourceQuantity, EnumItemClass SourceClass, int SourceId, IAttribute? OriginalRoot, Dictionary<int, AttributeStackingPlan> Plans);

        [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.TryMergeStacks))]
        internal static class MergePatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(CollectibleObject __instance, ItemStackMergeOperation __0, ICoreAPI ___api, out MergeState? __state)
            {
                __state = null;
                ItemStack? sink = __0?.SinkSlot?.Itemstack;
                ItemStack? source = __0?.SourceSlot?.Itemstack;
                if (__0 is null || sink is null || source is null || !AttributeStackingService.HasData(sink) && !AttributeStackingService.HasData(source) || !GameHooks.TryGet(___api, out AttributesAPI? attributes) || attributes is null)
                {
                    return true;
                }

                IAttribute sinkRoot = sink!.Attributes[AttributeStackingPlan.ROOT_KEY];
                IAttribute sourceRoot = source!.Attributes[AttributeStackingPlan.ROOT_KEY];
                if (AttributeStackingService.SamePayload(sinkRoot, sourceRoot))
                {
                    return true;
                }

                int maximum = Math.Min(__0!.RequestedQuantity,
                    Math.Min(source.StackSize, __instance.MaxStackSize - sink.StackSize));
                if (maximum is <= 0 or > MAXIMUM_PLANNED_QUANTITY)
                {
                    __0.MovedQuantity = 0;
                    __0.MovableQuantity = 0;
                    return false;
                }

                // Vanilla can move fewer items than requested, validate every possible result before it mutates slots
                Dictionary<int, AttributeStackingPlan> plans = [];
                for (int quantity = 1; quantity <= maximum; quantity++)
                {
                    if (!attributes.Stacking.TryPlan(sink, source, quantity, out AttributeStackingPlan? plan) || plan is null)
                    {
                        __0.MovedQuantity = 0;
                        __0.MovableQuantity = 0;
                        return false;
                    }

                    plans.Add(quantity, plan);
                }

                __state = new(sink, sink.StackSize, source.StackSize, source.Class, source.Id,
                    sinkRoot?.Clone(), plans);
                return true;
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(ItemStackMergeOperation __0, MergeState? __state)
            {
                if (__state is null || __0.MovedQuantity <= 0 ||
                    !__state.Plans.TryGetValue(__0.MovedQuantity, out AttributeStackingPlan? plan))
                {
                    return;
                }

                ItemStack? sink = __0.SinkSlot?.Itemstack;
                ItemStack? source = __0.SourceSlot?.Itemstack;
                if (!ReferenceEquals(sink, __state.Destination) || sink is null || sink.StackSize != __state.DestinationQuantity + __0.MovedQuantity || (source?.StackSize ?? 0) != __state.SourceQuantity - __0.MovedQuantity || source is not null && (source.Class != __state.SourceClass || source.Id != __state.SourceId) || !AttributeStackingService.SamePayload(sink.Attributes[AttributeStackingPlan.ROOT_KEY], __state.OriginalRoot))
                {
                    return; // A custom merge must have changed the state, do not overwrite its metadata
                }

                plan.ApplyTo(sink);
            }
        }
    }
}