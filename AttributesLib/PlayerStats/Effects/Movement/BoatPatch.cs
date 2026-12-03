using System.Diagnostics.CodeAnalysis;

using HarmonyLib;

using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(EntityBoat), nameof(EntityBoat.SpeedMultiplier), MethodType.Getter)]
    internal static class BoatPatch
    {
        [SuppressMessage("CodeQuality", "IDE0051")]
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Postfix(EntityBoat __instance, ref float __result)
        {
            Entity? driver = __instance.GetBehavior<EntityBehaviorSeatable>()?.Controller;
            __result *= Multiplier(driver, PlayerStatCodes.VEHICLE_MOVESPEED) * Multiplier(driver, PlayerStatCodes.BOAT_SPEED);
        }
    }
}
