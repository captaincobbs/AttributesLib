using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch]
    internal static class ManualHarvestSpeedPatch
    {
        [SuppressMessage("CodeQuality", "IDE0051")]
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(BlockBehaviorHarvestable), "OnBlockInteractStep");
            yield return AccessTools.DeclaredMethod(typeof(BlockBehaviorHarvestable), "OnBlockInteractStop");
        }

        [SuppressMessage("CodeQuality", "IDE0051")]
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Prefix(ref float __0, IPlayer __2) => __0 *= Math.Clamp(Multiplier(__2?.Entity, PlayerStatCodes.HARVEST_SPEED_MUL), 0.05f, 20f);
    }
}
