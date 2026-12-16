using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    /// <summary>Records successful bandage application for the status panel.</summary>
    [HarmonyPatch(typeof(CollectibleBehaviorHealingItem), nameof(CollectibleBehaviorHealingItem.OnHeldInteractStop))]
    internal static class HealingItemStatusTrackingPatch
    {
        private static void Postfix(EntityAgent __2)
        {
            if (__2 is not EntityPlayer player || player.World.Side != EnumAppSide.Server)
            {
                return;
            }

            player.WatchedAttributes.SetLong("attributeslibBandageAppliedAtMs", player.World.ElapsedMilliseconds);
            player.WatchedAttributes.MarkPathDirty("attributeslibBandageAppliedAtMs");
        }
    }
}
