using System.Diagnostics.CodeAnalysis;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(ItemWormGrunter), "spawnWorm")]
    internal static class WormYieldPatch
    {
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        [SuppressMessage("CodeQuality", "IDE0051")]
        private static void Prefix(EntityAgent __1, ref int __3)
        {
            if (__1.World.Side == EnumAppSide.Server && __3 > 0)
            {
                __3 = Vintagestory.API.MathTools.GameMath.RoundRandom(__1.World.Rand, __3 * Multiplier(__1, PlayerStatCodes.WORM_YIELD_MUL));
            }
        }
    }
}
