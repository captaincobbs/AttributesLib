using System.Collections.Generic;
using System.Reflection.Emit;

using HarmonyLib;

using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(BEBehaviorFruitingBush), nameof(BEBehaviorFruitingBush.GetRipeDrops))]
    internal static class BerryYieldPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => FruitYieldUtils.YieldMultiplier(instructions, PlayerStatCodes.BERRY_YIELD_MUL, OpCodes.Ldarg_1);
    }
}
