using System;
using System.Diagnostics.CodeAnalysis;

using HarmonyLib;

using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(BEBehaviorFruitingBush), nameof(BEBehaviorFruitingBush.GetHarvestDuration))]
    internal static class FruitingBushHarvestSpeedPatch
    {
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Postfix(Entity __1, ref float __result) => __result /= Math.Clamp(Multiplier(__1, PlayerStatCodes.HARVEST_SPEED_MUL), 0.05f, 20f);
    }
}
