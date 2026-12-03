using System;
using System.Runtime.CompilerServices;

using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats
{
    internal static class BarCapacityHandler
    {
        private const string HEALTH_MODIFIER_SOURCE = "cobbsclasses:maxHealthMul";
        private const string HUNGER_CAPACITY_KEY = "attributeslib:hungerCapacity";
        private const float VANILLA_HUNGER_CAPACITY = 1500f;
        private static readonly ConditionalWeakTable<EntityBehaviorHealth, object> _health = [];
        internal static void Refresh(IServerPlayer player)
        {
            if (player.Entity is not { Stats: { } stats } entity)
            {
                return;
            }

            if (entity.GetBehavior<EntityBehaviorHunger>() is { } hunger)
            {
                float multiplier = Math.Max(0.01f, PlayerStatHooks.ReadStat(stats, PlayerStatCodes.MAX_HUNGER_MUL));
                float current = hunger.MaxSaturation;
                float maximum = PlayerEffectPersistence.ResolveCapacity(
                    entity.Attributes, HUNGER_CAPACITY_KEY, current, VANILLA_HUNGER_CAPACITY, 0f, multiplier);
                if (current != maximum)
                {
                    hunger.MaxSaturation = maximum;
                    hunger.Saturation = Math.Min(hunger.Saturation, maximum);
                }
            }

            if (entity.GetBehavior<EntityBehaviorHealth>() is { } health)
            {
                float multiplier = Math.Max(0.01f, PlayerStatHooks.ReadStat(stats, PlayerStatCodes.MAX_HEALTHMUL));
                if (multiplier != 1f)
                {
                    _health.GetOrCreateValue(health);
                    health.SetMaxHealthModifiers(HEALTH_MODIFIER_SOURCE, health.BaseMaxHealth * (multiplier - 1f));
                }
                else if (_health.Remove(health))
                {
                    health.SetMaxHealthModifiers(HEALTH_MODIFIER_SOURCE, 0f);
                }
            }
        }

    }
}
