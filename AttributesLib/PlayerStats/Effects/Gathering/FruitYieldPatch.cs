using System.Collections.Generic;
using System.Reflection.Emit;

using HarmonyLib;

using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(BlockEntityFruitTreePart), nameof(BlockEntityFruitTreePart.OnBlockInteractStop))]
    internal static class FruitYieldPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => FruitYieldUtils.YieldMultiplier(instructions, PlayerStatCodes.FRUIT_YIELD_MUL, OpCodes.Ldarg_2);
    }
}
