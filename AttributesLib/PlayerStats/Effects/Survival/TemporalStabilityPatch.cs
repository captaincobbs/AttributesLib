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
        private static readonly ConditionalWeakTable<EntityPlayer, RateSample> _samples = [];
        private static readonly ConditionalWeakTable<EntityPlayer, CurrentRate> _currentRates = [];
        private static readonly ConditionalWeakTable<ICoreAPI, DiagnosticSettings> _diagnostics = [];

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

        private sealed class CurrentRate
        {
            public double Native;
            public double Trait;
        }

        public static bool TryGetCurrentRate(EntityPlayer player, out double rate)
        {
            if (_currentRates.TryGetValue(player, out CurrentRate? current))
            {
                rate = current.Native + current.Trait;
                return true;
            }

            rate = 0d;
            return false;
        }

        public static bool TryGetCurrentRates(EntityPlayer player, out double nativeRate, out double traitRate)
        {
            if (_currentRates.TryGetValue(player, out CurrentRate? current))
            {
                nativeRate = current.Native;
                traitRate = current.Trait;
                return true;
            }

            nativeRate = traitRate = 0d;
            return false;
        }

        public static void ConfigureDiagnostics(ICoreAPI api, bool enabled) => _diagnostics.GetOrCreateValue(api).Enabled = enabled;

        internal static double PerSecondChange(double rate, double elapsed) => double.IsFinite(rate) && double.IsFinite(elapsed) && elapsed > 0d ? rate * elapsed : 0d;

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
            if (behavior.entity is not EntityPlayer { Stats: { } stats } player)
            {
                return change;
            }

            if (change < 0d)
            {
                float resistance = stats.GetBlended(PlayerStatCodes.STABILITY_LOSS_RESISTANCE) - 1f;
                float environment = stats.GetBlended(PlayerStatCodes.ENVIRONMENT_STABILITY_RESISTANCE) - 1f;
                change *= 1f - Math.Clamp(resistance + environment, 0f, 1f);
            }
            else if (change > 0d)
            {
                change *= Math.Max(0f, PlayerStatHooks.ReadStat(stats, PlayerStatCodes.STABILITY_PASSIVE_RECOVERY));
            }

            double rate = stats.GetBlended(PlayerStatCodes.ENVIRONMENT_STABILITY_CHANGE) - 1f;
            double additionalChange = PerSecondChange(rate, elapsed);
            if (change < 0d || additionalChange < 0d)
            {
                float stormResistance = PlayerStatHooks.ReadStat(stats, PlayerStatCodes.STABILITY_RESIST_DURING_STORM) - 1f;
                if (stormResistance > 0f && player.Api?.ModLoader.GetModSystem<SystemTemporalStability>()?.StormData?.nowStormActive == true)
                {
                    float lossMultiplier = 1f - Math.Min(stormResistance, 1f);
                    change = change < 0d ? change * lossMultiplier : change;
                    additionalChange = additionalChange < 0d ? additionalChange * lossMultiplier : additionalChange;
                }
            }

            if (elapsed > 0f && double.IsFinite(elapsed))
            {
                CurrentRate current = _currentRates.GetOrCreateValue(player);
                current.Native = change / elapsed;
                current.Trait = additionalChange / elapsed;
            }

            // Stability is predicted by client, maintained by server, use server samples
            if (player.World.Side == EnumAppSide.Server && _diagnostics.TryGetValue(player.World.Api, out DiagnosticSettings? settings) && settings.Enabled)
            {
                RateSample sample = _samples.GetOrCreateValue(player);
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
