using System;
using System.Diagnostics.CodeAnalysis;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(EntityBehaviorBodyTemperature), "updateBodyTemperature")]
    internal static class DryingPatch
    {
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        [SuppressMessage("CodeQuality", "IDE0051")]
        private static void Prefix(EntityBehaviorBodyTemperature __instance, out float __state) => __state = __instance.Wetness;

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        [SuppressMessage("CodeQuality", "IDE0051")]
        private static void Postfix(EntityBehaviorBodyTemperature __instance, float __state)
        {
            float current = __instance.Wetness;
            if (current < __state && __instance.entity is EntityPlayer player)
            {
                __instance.Wetness = Math.Clamp(__state - (__state - current) * Multiplier(player, PlayerStatCodes.DRYING_SPEED_MUL), 0f, 1f);
            }
        }
    }
}
