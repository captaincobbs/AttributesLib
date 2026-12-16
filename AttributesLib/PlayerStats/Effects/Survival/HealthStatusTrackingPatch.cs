using System;
using System.Linq;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    /// <summary>Replicates server-owned damage-over-time details for the client status panel.</summary>
    [HarmonyPatch(typeof(EntityBehaviorHealth), "OnGameTick")]
    internal static class HealthStatusTrackingPatch
    {
        private static void Postfix(EntityBehaviorHealth __instance)
        {
            if (__instance.entity is not EntityPlayer player || player.World.Side != EnumAppSide.Server)
            {
                return;
            }

            DamageOverTimeEffect[] effects = __instance.ActiveDoTEffects.Where(effect => effect.TicksLeft > 0).ToArray();
            float poisonDamage = effects.Where(effect => effect.DamageType == EnumDamageType.Poison)
                .Sum(effect => Math.Max(0f, effect.Damage) * effect.TicksLeft);
            double poisonSeconds = effects.Where(effect => effect.DamageType == EnumDamageType.Poison)
                .Select(effect => effect.TicksLeft * effect.TickDuration.TotalSeconds).DefaultIfEmpty(0d).Max();
            double healSeconds = effects.Where(effect => effect.DamageType == EnumDamageType.Heal)
                .Select(effect => effect.TicksLeft * effect.TickDuration.TotalSeconds).DefaultIfEmpty(0d).Max();
            float healAmount = effects.Where(effect => effect.DamageType == EnumDamageType.Heal)
                .Sum(effect => Math.Max(0f, effect.Damage) * effect.TicksLeft);

            SetFloatIfChanged(player, "attributeslibPoisonDamage", poisonDamage);
            SetDoubleIfChanged(player, "attributeslibPoisonSeconds", poisonSeconds);
            SetDoubleIfChanged(player, "attributeslibBandageSeconds", healSeconds);
            SetFloatIfChanged(player, "attributeslibBandageHealth", healAmount);
        }

        private static void SetFloatIfChanged(EntityPlayer player, string key, float value)
        {
            if (Math.Abs(player.WatchedAttributes.GetFloat(key) - value) < 0.01f)
            {
                return;
            }

            player.WatchedAttributes.SetFloat(key, value);
            player.WatchedAttributes.MarkPathDirty(key);
        }

        private static void SetDoubleIfChanged(EntityPlayer player, string key, double value)
        {
            if (Math.Abs(player.WatchedAttributes.GetDouble(key) - value) < 0.05d)
            {
                return;
            }

            player.WatchedAttributes.SetDouble(key, value);
            player.WatchedAttributes.MarkPathDirty(key);
        }
    }
}
