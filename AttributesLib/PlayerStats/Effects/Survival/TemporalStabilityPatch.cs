using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(EntityBehaviorTemporalStabilityAffected), nameof(EntityBehaviorTemporalStabilityAffected.OnGameTick))]
    public static class TemporalStabilityPatch
    {
        private static readonly ConditionalWeakTable<EntityPlayer, RateSample> Samples = [];
        private static readonly ConditionalWeakTable<ICoreAPI, DiagnosticSettings> Diagnostics = [];

        private sealed class DiagnosticSettings
        {
            public bool Enabled;
        }

        private sealed class RateSample
        {
            public double Seconds;
            public double NativeChange;
            public double TraitChange;
            public double StartStability;
        }

        public static void ConfigureDiagnostics(ICoreAPI api, bool enabled)
        {
            Diagnostics.GetOrCreateValue(api).Enabled = enabled;
        }

        internal static double PerSecondChange(double rate, double elapsed)
        {
            return double.IsFinite(rate) && double.IsFinite(elapsed) && elapsed > 0d ? rate * elapsed : 0d;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> body = [.. instructions];
            MethodInfo getter = AccessTools.PropertyGetter(typeof(EntityBehaviorTemporalStabilityAffected), "OwnStability");
            int[] matches = [.. Enumerable.Range(0, body.Count - 2).Where(index => body[index].Calls(getter) && body[index + 1].opcode == OpCodes.Ldloc_2 && body[index + 2].opcode == OpCodes.Add)];
            RequireMatches(matches.Length, 1, "temporal stability change");
            body.InsertRange(matches[0] + 2,
            [
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(TemporalStabilityPatch), nameof(AdjustChange)))
            ]);
            return body;
        }

        private static double AdjustChange(double change, EntityBehaviorTemporalStabilityAffected behavior, float elapsed)
        {
            if (behavior.entity is not EntityPlayer player)
            {
                return change;
            }

            if (change < 0d)
            {
                float resistance = player.Stats.GetBlended(PlayerStatCodes.StabilityLossResistance) - 1f;
                float environment = player.Stats.GetBlended(PlayerStatCodes.EnvironmentStabilityResistance) - 1f;
                change *= 1f - Math.Clamp(resistance + environment, 0f, 1f);
            }

            double rate = player.Stats.GetBlended(PlayerStatCodes.EnvironmentStabilityChange) - 1f;
            double additionalChange = PerSecondChange(rate, elapsed);

            // Stability is predicted by client, maintained by server, use server samples
            if (player.World.Side == EnumAppSide.Server && Diagnostics.TryGetValue(player.World.Api, out DiagnosticSettings? settings) && settings.Enabled)
            {
                RateSample sample = Samples.GetOrCreateValue(player);
                if (sample.Seconds == 0d)
                {
                    sample.StartStability = behavior.OwnStability;
                }
                if (float.IsFinite(elapsed) && elapsed > 0f)
                {
                    sample.Seconds += elapsed;
                    sample.NativeChange += change;
                    sample.TraitChange += additionalChange;
                }
                if (sample.Seconds >= 10d)
                {
                    player.World.Logger.Notification($"AttributesLib stability {player.PlayerUID}: {sample.Seconds:F2}s, " +
                        $"native {sample.NativeChange / sample.Seconds:P3}/s, trait {sample.TraitChange / sample.Seconds:P3}/s, " +
                        $"stability {sample.StartStability:P1} -> {Math.Clamp(behavior.OwnStability + change + additionalChange, 0d, 1d):P1}.");
                    sample.Seconds = 0d;
                    sample.NativeChange = 0d;
                    sample.TraitChange = 0d;
                }
            }

            return change + additionalChange;
        }
    }
}
