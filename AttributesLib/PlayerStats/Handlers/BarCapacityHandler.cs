using System;
using System.Runtime.CompilerServices;

using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats
{
    internal static class BarCapacityHandler
    {
        private const string HealthModifierSource = "cobbsclasses:maxHealthMul";
        private const string HungerCapacityKey = "attributeslib:hungerCapacity";
        private const float VanillaHungerCapacity = 1500f;
        private static readonly ConditionalWeakTable<EntityBehaviorHealth, object> Health = [];
        internal static void Refresh(IServerPlayer player)
        {
            if (player.Entity is not { Stats: { } stats } entity)
            {
                return;
            }

            if (entity.GetBehavior<EntityBehaviorHunger>() is { } hunger)
            {
                float multiplier = Math.Max(0.01f, PlayerStatHooks.ReadStat(stats, PlayerStatCodes.MaxHungerMul));
                float current = hunger.MaxSaturation;
                float maximum = PlayerEffectPersistence.ResolveCapacity(
                    entity.Attributes, HungerCapacityKey, current, VanillaHungerCapacity, 0f, multiplier);
                if (current != maximum)
                {
                    hunger.MaxSaturation = maximum;
                    hunger.Saturation = Math.Min(hunger.Saturation, maximum);
                }
            }

            if (entity.GetBehavior<EntityBehaviorHealth>() is { } health)
            {
                float multiplier = Math.Max(0.01f, PlayerStatHooks.ReadStat(stats, PlayerStatCodes.MaxHealthmul));
                if (multiplier != 1f)
                {
                    Health.GetOrCreateValue(health);
                    health.SetMaxHealthModifiers(HealthModifierSource, health.BaseMaxHealth * (multiplier - 1f));
                }
                else if (Health.Remove(health))
                {
                    health.SetMaxHealthModifiers(HealthModifierSource, 0f);
                }
            }
        }

    }
}
