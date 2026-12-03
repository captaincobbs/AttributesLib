using System;
using System.Runtime.CompilerServices;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats
{
    internal static class PlayerBreathCapacity
    {
        private const string STATE_KEY = "attributeslib:breath";
        private const int DEFAULT_CAPACITY = 40000;
        private static readonly ConditionalWeakTable<EntityBehaviorBreathe, CapacityState> _states = [];

        private sealed class CapacityState
        {
            public float ConfiguredCapacity;
            public bool FirstRefresh = true;
        }

        internal static void Initialize(EntityBehaviorBreathe breathing, EntityPlayer player, JsonObject properties)
        {
            CapacityState state = _states.GetOrCreateValue(breathing);
            state.ConfiguredCapacity = properties["maxoxygen"].AsFloat(GetConfiguredCapacity(player));
            state.FirstRefresh = true;
        }

        internal static void Refresh(EntityBehaviorBreathe breathing, EntityPlayer player)
        {
            CapacityState state = _states.GetValue(breathing, _ => new CapacityState { ConfiguredCapacity = GetConfiguredCapacity(player) });
            float actual = breathing.MaxOxygen;
            if (!float.IsFinite(actual) || actual <= 0f)
            {
                return;
            }

            float multiplier = Math.Max(0.01f, PlayerStatHooks.ReadStat(player.Stats, PlayerStatCodes.BREATH_CAPACITY));
            ITreeAttribute? saved = player.Attributes.GetTreeAttribute(STATE_KEY);
            float unmodified = actual;
            if (saved is not null && saved.GetFloat("applied") == actual && saved.GetFloat("base") is > 0f and < float.PositiveInfinity)
            {
                unmodified = saved.GetFloat("base");
            }
            else if (state.FirstRefresh && multiplier != 1f && actual == ScaleCapacity(state.ConfiguredCapacity, multiplier))
            {
                // Recognize the capacity already saved by older CobbsClasses versions.
                unmodified = state.ConfiguredCapacity;
            }

            state.FirstRefresh = false;
            if (multiplier == 1f && saved is null)
            {
                return;
            }

            float maximum = ScaleCapacity(unmodified, multiplier);
            if (maximum != actual)
            {
                breathing.MaxOxygen = maximum;
                breathing.Oxygen = Math.Min(breathing.Oxygen, maximum);
            }

            if (multiplier == 1f)
            {
                player.Attributes.RemoveAttribute(STATE_KEY);
            }
            else if (saved?.GetFloat("base") != unmodified || saved.GetFloat("applied") != maximum)
            {
                ITreeAttribute record = player.Attributes.GetOrAddTreeAttribute(STATE_KEY);
                record.SetFloat("base", unmodified);
                record.SetFloat("applied", maximum);
            }
        }

        private static float GetConfiguredCapacity(EntityPlayer player) => player.World.Config.GetAsInt("lungCapacity", DEFAULT_CAPACITY);

        private static float ScaleCapacity(float baseline, float multiplier) => (float)Math.Clamp((double)baseline * multiplier, 0d, float.MaxValue);
    }
}
