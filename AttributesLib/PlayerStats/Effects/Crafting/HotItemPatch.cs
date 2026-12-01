using System;

using HarmonyLib;

using Vintagestory.API.Common;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(InventoryBase), "DropSlotIfHot")]
    internal static class HotItemPatch
    {
        internal static bool IsCookedMeat(CollectibleObject collectible)
        {
            string? path = collectible.Code?.Path;
            if (path is null || !path.EndsWith("-cooked", StringComparison.Ordinal))
            {
                return false;
            }

            if (collectible.Code?.Domain == "game" && path is "redmeat-cooked" or "bushmeat-cooked" or "poultry-cooked" or "fish-cooked" or "fishchunk-cooked")
            {
                return true;
            }

            return Array.Exists(collectible.Attributes?["foodTags"].AsArray<string>() ?? [], tag => tag == "meat");
        }

        private static bool Prefix(ItemSlot __0, IPlayer? __1)
        {
            if (__0?.Itemstack?.Collectible is { } collectible && IsCookedMeat(collectible))
            {
                return false;
            }

            string stat = __0?.Inventory?.ClassName == "craftinggrid" ? PlayerStatCodes.CanCraftHotItems : PlayerStatCodes.CanHoldHotItems;
            return (__1?.Entity?.Stats.GetBlended(stat) ?? 1f) <= 1f;
        }
    }
}
