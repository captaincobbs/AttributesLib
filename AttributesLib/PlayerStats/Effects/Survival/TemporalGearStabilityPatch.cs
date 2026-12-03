using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(ItemKnife), nameof(ItemKnife.OnHeldInteractStep))]
    internal static class TemporalGearStabilityPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> body = [.. instructions];
            MethodInfo addStability = AccessTools.Method(typeof(EntityBehaviorTemporalStabilityAffected),
                "AddStability", [typeof(double)]);
            List<int> calls = [];
            for (int index = 0; index < body.Count; index++)
            {
                if (body[index].Calls(addStability))
                {
                    calls.Add(index);
                }
            }

            RequireMatches(calls.Count, 1, "stability gained from using a temporal gear");
            int callIndex = calls[0];
            CodeInstruction originalCall = body[callIndex];
            CodeInstruction loadPlayer = new(OpCodes.Ldarg_3);
            loadPlayer.labels.AddRange(originalCall.labels);
            originalCall.labels.Clear();
            body.InsertRange(callIndex,
            [
                loadPlayer,
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(TemporalGearStabilityPatch), nameof(ScaleGain)))
            ]);
            return body;
        }

        private static double ScaleGain(double gain, EntityAgent user)
        {
            if (gain > 0d && user is EntityPlayer { Stats: { } stats })
            {
                return gain * Math.Max(0f, PlayerStatHooks.ReadStat(stats, PlayerStatCodes.STABILITY_FROM_GEARS));
            }

            return gain;
        }
    }
}
