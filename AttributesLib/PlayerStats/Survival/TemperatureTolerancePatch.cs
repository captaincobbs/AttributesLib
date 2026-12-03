using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using AttributesLib.Lifecycle;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Survival
{
    [HarmonyPatch(typeof(EntityBehaviorBodyTemperature), "updateBodyTemperature")]
    internal static class TemperatureTolerancePatch
    {
        [SuppressMessage("CodeQuality", "IDE0051")]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo originalField = AccessTools.Field(typeof(EntityBehaviorBodyTemperature), "bodyTemperatureResistance");
            MethodInfo adjust = AccessTools.Method(typeof(TemperatureTolerancePatch), nameof(AdjustColdThreshold));
            List<CodeInstruction> body = [.. instructions];
            int matches = body.Count(instruction => instruction.LoadsField(originalField));
            RequireMatches(matches, 2, "body temperature");

            MethodInfo wetnessGetter = AccessTools.PropertyGetter(typeof(EntityBehaviorBodyTemperature), nameof(EntityBehaviorBodyTemperature.Wetness));
            MethodInfo adjustWetness = AccessTools.Method(typeof(TemperatureTolerancePatch), nameof(AdjustWetnessPenalty));
            RequireMatches(body.Count(instruction => instruction.Calls(wetnessGetter)), 2, "wetness cooling");
            int wetnessReads = 0;

            foreach (CodeInstruction instruction in body)
            {
                yield return instruction;
                if (instruction.Calls(wetnessGetter) && ++wetnessReads == 2)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, adjustWetness);
                }

                if (instruction.LoadsField(originalField))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, adjust);
                }
            }
        }

        private static float AdjustColdThreshold(float threshold, EntityBehaviorBodyTemperature temperature)
        {
            float bonus = temperature.entity is EntityPlayer { Stats: not null } player && GameHooks.TryGet(player.World, out _) ? PlayerStatHooks.ReadStat(player.Stats, PlayerStatCodes.COLD_TEMPERATURE_RANGE) - 1f : 0f;

            return threshold - bonus;
        }

        private static float AdjustWetnessPenalty(float wetness, EntityBehaviorBodyTemperature temperature)
        {
            if (temperature.entity is EntityPlayer { Stats: not null } player && GameHooks.TryGet(player.World, out _))
            {
                float resistance = Math.Clamp(PlayerStatHooks.ReadStat(player.Stats, PlayerStatCodes.WET_RESISTANCE) - 1f, 0f, 1f);
                return wetness * (1f - resistance);
            }

            return wetness;
        }
    }
}
