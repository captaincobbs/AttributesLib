using System;
using System.Diagnostics.CodeAnalysis;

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
            return path is not null && path.EndsWith("-cooked", StringComparison.Ordinal) && (collectible.Code?.Domain == "game" && path is "redmeat-cooked" or "bushmeat-cooked" or "poultry-cooked" or "fish-cooked" or "fishchunk-cooked" || Array.Exists(collectible.Attributes?["foodTags"].AsArray<string>() ?? [], tag => tag == "meat"));
        }

        [SuppressMessage("CodeQuality", "IDE0051")]
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static bool Prefix(ItemSlot __0, IPlayer? __1)
        {
            if (__0?.Itemstack?.Collectible is { } collectible && IsCookedMeat(collectible))
            {
                return false;
            }

            string stat = __0?.Inventory?.ClassName == "craftinggrid" ? PlayerStatCodes.CAN_CRAFT_HOT_ITEMS : PlayerStatCodes.CAN_HOLD_HOT_ITEMS;
            return (__1?.Entity?.Stats.GetBlended(stat) ?? 1f) <= 1f;
        }
    }
}
