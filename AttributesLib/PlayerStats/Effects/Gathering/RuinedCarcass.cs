using System;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    internal static class RuinedCarcass
    {
        internal const string CONDITION_KEY = "attributeslib:carcassYieldFactor";

        private static readonly System.Func<EntityBehaviorHarvestable, float> _nativeYieldFactor = AccessTools.MethodDelegate<System.Func<EntityBehaviorHarvestable, float>>(AccessTools.PropertyGetter(typeof(EntityBehaviorHarvestable), "dropQuantityMultiplier"));

        internal static float ReadNativeYieldFactor(EntityBehaviorHarvestable harvest) => _nativeYieldFactor(harvest);

        internal static float Adjust(float nativeFactor, IPlayer? player)
        {
            if (!float.IsFinite(nativeFactor) || nativeFactor is < 0f or >= 1f)
            {
                return nativeFactor;
            }

            float remainingPenalty = Math.Clamp(PlayerStatPatchUtilities.Multiplier(player?.Entity, PlayerStatCodes.RUINED_CARCASS_PENALTY), 0f, 1f);
            return 1f - (1f - nativeFactor) * remainingPenalty;
        }
    }
}
