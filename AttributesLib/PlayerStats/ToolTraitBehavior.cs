using System.Collections.Generic;
using System.Linq;

using AttributesLib.API;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.PlayerStats
{
    public sealed class ToolTraitBehavior : CollectibleBehavior, IPlayerDurabilityStats
    {
        private string?[] speedTraits = [];
        private string?[] durabilityLossTraits = [];
        private string?[] reachTraits = [];

        public ToolTraitBehavior(CollectibleObject collectible) : base(collectible) { }

        public override void Initialize(JsonObject properties)
        {
            base.Initialize(properties);
            speedTraits = properties["speedStat"].AsArray<string>() ?? [];
            durabilityLossTraits = properties["durabilityLossStat"].AsArray<string>() ?? [];
            reachTraits = properties["reachStat"].AsArray<string>() ?? [];
        }

        internal void ConfigureDurabilityCategories(bool isTool, bool isWeapon)
        {
            if (!isTool && !isWeapon)
            {
                return;
            }

            durabilityLossTraits = [.. durabilityLossTraits, PlayerStatCodes.GlobalDurabilityLoss];
            if (isTool)
            {
                durabilityLossTraits = [.. durabilityLossTraits, PlayerStatCodes.ToolDurabilityLoss];
            }
            if (isWeapon)
            {
                durabilityLossTraits = [.. durabilityLossTraits, PlayerStatCodes.WeaponDurabilityLoss];
            }
            durabilityLossTraits = [.. durabilityLossTraits.Distinct()];
        }

        public override float GetMiningSpeed(ItemStack itemstack, BlockSelection blockSel, Block block, IPlayer player, ref EnumHandling bhHandling)
        {
            float multiplier = GetMultiplier(player.Entity, speedTraits);
            if (multiplier != 1f)
            {
                bhHandling = EnumHandling.Handled;
            }

            return multiplier;
        }

        IReadOnlyList<string?> IPlayerDurabilityStats.DurabilityStatCodes => durabilityLossTraits;

        internal bool IsWeapon => durabilityLossTraits.Contains(PlayerStatCodes.WeaponDurabilityLoss);

        public float GetReachBonus(EntityPlayer player)
        {
            float bonus = 0f;
            foreach (string? statName in reachTraits)
            {
                if (!string.IsNullOrWhiteSpace(statName) && statName != PlayerStatCodes.GlobalReach)
                {
                    bonus += PlayerStatMath.GetAdditive(player.Stats, statName);
                }
            }

            return bonus;
        }

        private static float GetMultiplier(EntityPlayer? player, string?[] statNames) => PlayerStatMath.Combine(player?.Stats, statNames);
    }
}
