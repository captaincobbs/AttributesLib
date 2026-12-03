using System;
using System.Collections.Generic;
using System.Linq;

using AttributesLib.API;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.PlayerStats
{
    public sealed class ToolTraitBehavior : CollectibleBehavior, IPlayerDurabilityStats
    {
        private string?[] _speedTraits = [];
        private string?[] _durabilityLossTraits = [];
        private string?[] _reachTraits = [];

        public ToolTraitBehavior(CollectibleObject collectible) : base(collectible) { }

        public override void Initialize(JsonObject properties)
        {
            ArgumentNullException.ThrowIfNull(properties);
            base.Initialize(properties);
            _speedTraits = properties["speedStat"].AsArray<string>() ?? [];
            _durabilityLossTraits = properties["durabilityLossStat"].AsArray<string>() ?? [];
            _reachTraits = properties["reachStat"].AsArray<string>() ?? [];
        }

        internal void ConfigureDurabilityCategories(bool isTool, bool isWeapon)
        {
            if (!isTool && !isWeapon)
            {
                return;
            }

            _durabilityLossTraits = [.. _durabilityLossTraits, PlayerStatCodes.GLOBAL_DURABILITY_LOSS];
            if (isTool)
            {
                _durabilityLossTraits = [.. _durabilityLossTraits, PlayerStatCodes.TOOL_DURABILITY_LOSS];
            }
            if (isWeapon)
            {
                _durabilityLossTraits = [.. _durabilityLossTraits, PlayerStatCodes.WEAPON_DURABILITY_LOSS];
            }
            _durabilityLossTraits = [.. _durabilityLossTraits.Distinct()];
        }

        public override float GetMiningSpeed(ItemStack itemstack, BlockSelection blockSel, Block block, IPlayer player, ref EnumHandling bhHandling)
        {
            ArgumentNullException.ThrowIfNull(player, nameof(player));
            float multiplier = GetMultiplier(player.Entity, _speedTraits);
            if (multiplier != 1f)
            {
                bhHandling = EnumHandling.Handled;
            }

            return multiplier;
        }

        IReadOnlyList<string?> IPlayerDurabilityStats.DurabilityStatCodes => _durabilityLossTraits;

        internal bool IsWeapon => _durabilityLossTraits.Contains(PlayerStatCodes.WEAPON_DURABILITY_LOSS);

        public float GetReachBonus(EntityPlayer player)
        {
            ArgumentNullException.ThrowIfNull(player);
            float bonus = 0f;
            foreach (string? statName in _reachTraits)
            {
                if (!string.IsNullOrWhiteSpace(statName) && statName != PlayerStatCodes.GLOBAL_REACH)
                {
                    bonus += PlayerStatMath.GetAdditive(player.Stats, statName);
                }
            }

            return bonus;
        }

        private static float GetMultiplier(EntityPlayer? player, string?[] statNames) => PlayerStatMath.Combine(player?.Stats, statNames);
    }
}
