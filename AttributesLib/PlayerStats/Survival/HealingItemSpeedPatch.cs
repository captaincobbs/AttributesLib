using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Survival
{
    [HarmonyPatch]
    internal static class HealingItemSpeedPatch
    {
        [SuppressMessage("CodeQuality", "IDE0051")]
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(CollectibleBehaviorHealingItem), "OnHeldInteractStep");
            yield return AccessTools.DeclaredMethod(typeof(CollectibleBehaviorHealingItem), "OnHeldInteractStop");
            yield return AccessTools.DeclaredMethod(typeof(CollectibleBehaviorHealingItem), "OnHeldInteractCancel");
        }

        [SuppressMessage("CodeQuality", "IDE0051")]
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Prefix(ref float __0, EntityAgent __2) => __0 *= Math.Clamp(Multiplier(__2, PlayerStatCodes.HEALING_ITEM_SPEED_MUL), 0.05f, 20f);
    }
}
