using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    internal static class CapacityInventoryPatch
    {
        private const string CAPACITY_KEY = "cobbsclasses:bagCapacity";
        private const string FIRST_OWNED_KEY = "cobbsclasses:bagCapacityFirstOwned";
        private const string STAT_KEY = "cobbsclasses:bagCapacityStat";
        private const string PERSONAL = PlayerStatCodes.BACKPACK_INVENTORY_MULTIPLIER;
        private const string MOUNT = PlayerStatCodes.ANIMAL_INVENTORY_MULTIPLIER;
        private const string VEHICLE = PlayerStatCodes.VEHICLE_INVENTORY_MULTIPLIER;
        private static readonly ConditionalWeakTable<ItemSlot, Overflow> _restrictedSlots = [];
        private static readonly ConditionalWeakTable<ItemSlot, CursorOrigin> _cursorOrigins = [];
        [ThreadStatic]
        private static IPlayer? _actingPlayer;

        internal static void Register(Harmony harmony)
        {
            foreach (Type patch in new[] { typeof(OpenAttachedBag), typeof(RefreshAttachedSlots), typeof(BuildBagSlots), typeof(ActivateSlot), typeof(MoveInto), typeof(CanTakeFrom), typeof(Swap), typeof(NetworkSwap) })
            {
                harmony.CreateClassProcessor(patch).Patch();
            }
        }

        private static void SetCapacity(ItemStack bag, string stat, EntityPlayer player, int normal)
        {
            float factor = Multiplier(player, stat);
            if (!float.IsFinite(factor) || factor <= 1f || normal <= 0)
            {
                return;
            }

            int expanded = GetCapacity(normal, factor, stat == PERSONAL);
            if (expanded > normal && expanded >= bag.Attributes.GetInt(CAPACITY_KEY))
            {
                bag.Attributes.SetInt(CAPACITY_KEY, expanded);
                bag.Attributes.SetString(STAT_KEY, stat);
            }
        }

        private static int GetCapacity(int normal, float factor, bool roundUp)
        {
            if (!float.IsFinite(factor) || factor <= 1f)
            {
                return normal;
            }

            double bonus = normal * (double)(factor - 1f);
            return normal + (int)Math.Clamp(roundUp ? Math.Ceiling(bonus - 0.00001d) : Math.Floor(bonus + 0.00001d), 0d, 64d);
        }

        [HarmonyPatch(typeof(AttachedContainerWorkspace), nameof(AttachedContainerWorkspace.OnInteract))]
        private static class OpenAttachedBag
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(ItemSlot __0, Entity __2, EntityAgent __3)
            {
                if (__3 is not EntityPlayer player || __0?.Itemstack is not { } bag
                    || bag.Collectible.GetCollectibleInterface<IHeldBag>() is not { } heldBag)
                {
                    return;
                }

                string stat;
                if (__2 is EntityBoat)
                {
                    stat = VEHICLE;
                }
                else if (__2 is EntityAgent && __2 is not EntityPlayer && __2.GetBehavior<EntityBehaviorAttachable>() is not null)
                {
                    stat = MOUNT;
                }
                else
                {
                    return;
                }

                int old = bag.Attributes.GetInt(CAPACITY_KEY);
                string? oldStat = bag.Attributes.GetString(STAT_KEY);
                int normal = heldBag.GetQuantitySlots(bag);
                SetCapacity(bag, stat, player, normal);
                if (bag.Attributes.GetInt(CAPACITY_KEY) > normal)
                {
                    bag.Attributes.SetString(STAT_KEY, stat);
                }
                if (old != bag.Attributes.GetInt(CAPACITY_KEY) || oldStat != bag.Attributes.GetString(STAT_KEY))
                {
                    __0.MarkDirty();
                }
            }
        }

        [HarmonyPatch(typeof(AttachedContainerWorkspace), "TryLoadInv")]
        private static class RefreshAttachedSlots
        {
            [SuppressMessage("CodeQuality", "IDE0051")]
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(AttachedContainerWorkspace __instance, bool __result)
            {
                if (!__result || __instance.WrapperInv is not { } inventory)
                {
                    return;
                }

                BagInventory bags = __instance.BagInventory;
                bool hasRestrictedSlots = false;
                for (int index = 0; index < bags.Count; index++)
                {
                    if (_restrictedSlots.TryGetValue(bags[index], out _))
                    {
                        hasRestrictedSlots = true;
                        break;
                    }
                }
                if (!hasRestrictedSlots)
                {
                    return;
                }
                if (bags.Count > inventory.Count)
                {
                    inventory.AddSlots(bags.Count - inventory.Count);
                }

                for (int index = 0; index < Math.Min(inventory.Count, bags.Count); index++)
                {
                    inventory[index] = bags[index];
                }
            }
        }

        [HarmonyPatch(typeof(CollectibleBehaviorHeldBag), nameof(CollectibleBehaviorHeldBag.GetOrCreateSlots))]
        private static class BuildBagSlots
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(CollectibleBehaviorHeldBag __instance, ItemStack __0, InventoryBase __1, int __2, List<ItemSlotBagContent> __result)
            {
                int normal = __instance.GetQuantitySlots(__0);
                int priorCapacity = __0.Attributes.GetInt(CAPACITY_KEY);
                if (__1 is InventoryBasePlayer personal && personal.Api is not null && personal.Player?.Entity is { } owner)
                {
                    SetCapacity(__0, PERSONAL, owner, normal);
                }

                int expanded = Math.Clamp(__0.Attributes.GetInt(CAPACITY_KEY), normal, normal + 64);
                string? storedStat = __0.Attributes.GetString(STAT_KEY);
                string? stat = __1 is InventoryBasePlayer ? PERSONAL : storedStat;
                if (storedStat is not (PERSONAL or MOUNT or VEHICLE) || stat is not (PERSONAL or MOUNT or VEHICLE) || expanded <= normal || __result.Count == 0)
                {
                    return;
                }

                int firstOwned = __0.Attributes.GetInt(FIRST_OWNED_KEY, -1);
                if (firstOwned < normal)
                {
                    // Do not claim slots another mod has supplied, existing saved capacities without ownership data retain their legacy range
                    firstOwned = priorCapacity > normal ? normal : Math.Max(normal, __result.Count);
                    __0.Attributes.SetInt(FIRST_OWNED_KEY, firstOwned);
                }
                ItemSlotBagContent template = __result[0];
                while (__result.Count < expanded)
                {
                    __result.Add(new ItemSlotBagContent(__1, __2, __result.Count, template.StorageType)
                    {
                        CanStoreTags = template.CanStoreTags
                    });
                }

                for (int index = firstOwned; index < Math.Min(expanded, __result.Count); index++)
                {
                    ItemSlot slot = __result[index];
                    _restrictedSlots.Remove(slot);
                    _restrictedSlots.Add(slot, new Overflow(stat, normal, index));
                    slot.HexBackgroundColor = "#747474";
                }
            }
        }

        private static bool MayDeposit(ItemSlot target, ItemSlot source)
        {
            if (source.Empty || !_restrictedSlots.TryGetValue(target, out Overflow? restriction))
            {
                return true;
            }

            if ((target.Inventory is not null && ReferenceEquals(target.Inventory, source.Inventory)) || (_cursorOrigins.TryGetValue(source, out CursorOrigin? origin) && ReferenceEquals(origin.Stack, source.Itemstack) && ReferenceEquals(origin.Inventory, target.Inventory)))
            {
                return true;
            }

            IPlayer? actor = _actingPlayer;
            if (restriction.Stat == PERSONAL && actor is null && target.Inventory is InventoryBasePlayer personal)
            {
                actor = personal.Player;
            }
            return actor?.Entity is { } player && restriction.Index < GetCapacity(restriction.Normal, Multiplier(player, restriction.Stat), restriction.Stat == PERSONAL);
        }

        [HarmonyPatch(typeof(InventoryBase), nameof(InventoryBase.ActivateSlot))]
        private static class ActivateSlot
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(InventoryBase __instance, int __0, ItemSlot __1, ItemStackMoveOperation __2, out Interaction __state)
            {
                __state = new Interaction(_actingPlayer, __1.Itemstack, __0 >= 0 && __0 < __instance.Count ? __instance[__0].Itemstack : null, __1.StackSize);
                _actingPlayer = __2.ActingPlayer ?? _actingPlayer;
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(InventoryBase __instance, ItemSlot __1, Interaction __state)
            {
                if (__1.Itemstack is { } stack && __state.Slot is { } previous && (!ReferenceEquals(stack, __state.Cursor) || __1.StackSize > __state.Count) && stack.Collectible == previous.Collectible)
                {
                    bool mixedWithOutsideItems = ReferenceEquals(stack, __state.Cursor) && (!_cursorOrigins.TryGetValue(__1, out CursorOrigin? origin) || !ReferenceEquals(origin.Inventory, __instance));
                    _cursorOrigins.Remove(__1);
                    if (!mixedWithOutsideItems)
                    {
                        _cursorOrigins.Add(__1, new CursorOrigin(__instance, stack));
                    }
                }
                else if (!ReferenceEquals(__state.Cursor, __1.Itemstack))
                {
                    _cursorOrigins.Remove(__1);
                }
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Finalizer(Interaction __state) => _actingPlayer = __state.Player;
        }

        [HarmonyPatch(typeof(ItemSlot), nameof(ItemSlot.TryPutInto), [typeof(ItemSlot), typeof(ItemStackMoveOperation)], [ArgumentType.Normal, ArgumentType.Ref])]
        private static class MoveInto
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(ItemSlot __instance, ItemSlot __0, ItemStackMoveOperation __1, out IPlayer? __state)
            {
                __state = _actingPlayer;
                _actingPlayer = __1.ActingPlayer ?? _actingPlayer;
                return MayDeposit(__0, __instance);
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Finalizer(IPlayer? __state) => _actingPlayer = __state;
        }

        [HarmonyPatch(typeof(ItemSlot), nameof(ItemSlot.CanTakeFrom))]
        private static class CanTakeFrom
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(ItemSlot __instance, ItemSlot __0) => MayDeposit(__instance, __0);
        }

        [HarmonyPatch(typeof(ItemSlot), nameof(ItemSlot.TryFlipWith))]
        private static class Swap
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(ItemSlot __instance, ItemSlot __0) => MayDeposit(__instance, __0) && MayDeposit(__0, __instance);
        }

        [HarmonyPatch(typeof(InventoryBase), nameof(InventoryBase.TryFlipItemStack))]
        private static class NetworkSwap
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(IPlayer __0, out IPlayer? __state)
            {
                __state = _actingPlayer;
                _actingPlayer = __0 ?? _actingPlayer;
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Finalizer(IPlayer? __state) => _actingPlayer = __state;
        }

        private sealed record Overflow(string Stat, int Normal, int Index);
        private sealed record CursorOrigin(InventoryBase Inventory, ItemStack Stack);
        private readonly record struct Interaction(IPlayer? Player, ItemStack? Cursor, ItemStack? Slot, int Count);
    }
}
