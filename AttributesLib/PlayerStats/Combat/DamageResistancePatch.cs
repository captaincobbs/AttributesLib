using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using AttributesLib.Lifecycle;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Combat
{
    [HarmonyPatch(typeof(EntityBehaviorHealth), nameof(EntityBehaviorHealth.OnEntityReceiveDamage))]
    internal static class DamageResistancePatch
    {
        internal const float MINIMUM_RESISTANCE = 0f;
        internal const float MAXIMUM_RESISTANCE = 2f;
        private static readonly HashSet<string> _resistanceStats = GetResistanceStats();

        internal static bool IsResistanceStat(string code) => _resistanceStats.Contains(code);

        private static HashSet<string> GetResistanceStats()
        {
            HashSet<string> stats =
            [
                PlayerStatCodes.DAMAGE_RESISTANCE, PlayerStatCodes.ANIMAL_RESISTANCE, PlayerStatCodes.PLAYER_RESISTANCE,
                PlayerStatCodes.BEE_RESISTANCE, PlayerStatCodes.RUSTED_RESISTANCE, PlayerStatCodes.MECHANICAL_RESISTANCE,
                PlayerStatCodes.LANDING_DAMAGE_RESISTANCE, PlayerStatCodes.FALLING_BLOCK_RESISTANCE
            ];
            foreach (EnumDamageType type in Enum.GetValues<EnumDamageType>())
            {
                if (GetTypeResistance(type) is { } stat)
                {
                    stats.Add(stat);
                }
            }

            return stats;
        }

        private sealed class DamageSourceTags(ICoreAPI game)
        {
            internal readonly TagSetFast Animal = GetTag(game, "animal");
            internal readonly TagSetFast RustCreature = GetTag(game, "rust-creature");
            internal readonly TagSetFast Mechanical = GetTag(game, "mechanical");

            private static TagSetFast GetTag(ICoreAPI game, string code)
            {
                game.EntityTagRegistry.TryCreateTagSet(out TagSetFast tag, [code]);
                return tag;
            }
        }

        private static readonly ConditionalWeakTable<ICoreAPI, DamageSourceTags> _tags = [];
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Prefix(EntityBehaviorHealth __instance, DamageSource? damageSource, ref float damage)
        {
            if (__instance.entity is not EntityPlayer player || player.Stats is null || player.World?.Side != EnumAppSide.Server || !GameHooks.TryGet(player.World, out _) || !(damage > 0f) || damageSource is null || damageSource.Type == EnumDamageType.Heal)
            {
                return;
            }

            damage *= RemainingDamage(player, PlayerStatCodes.DAMAGE_RESISTANCE);
            damage *= RemainingDamage(player, GetSourceResistance(damageSource, player.Api));
            if (damageSource.Duration <= TimeSpan.Zero)
            {
                damage *= RemainingDamage(player, GetTypeResistance(damageSource.Type));
                damage *= RemainingDamage(player, GetImpactResistance(damageSource));
            }
        }

        internal static string? GetImpactResistance(DamageSource damageSource)
        {
            return damageSource switch
            {
                { Source: EnumDamageSource.Fall, Type: EnumDamageType.Gravity } => PlayerStatCodes.LANDING_DAMAGE_RESISTANCE,
                { Type: EnumDamageType.Crushing, SourceEntity: EntityBlockFalling } => PlayerStatCodes.FALLING_BLOCK_RESISTANCE,
                { Source: EnumDamageSource.Block, Type: EnumDamageType.Crushing, SourceBlock: not null, SourcePos: not null }
                    => PlayerStatCodes.FALLING_BLOCK_RESISTANCE,
                _ => null
            };
        }

        private static string? GetSourceResistance(DamageSource damageSource, ICoreAPI? game)
        {
            Entity? attacker = damageSource.GetCauseEntity();
            if (attacker is EntityBeeMob || damageSource.SourceEntity is EntityBeeMob)
            {
                return PlayerStatCodes.BEE_RESISTANCE;
            }

            if (attacker is null)
            {
                return null;
            }

            if (attacker is EntityPlayer)
            {
                return PlayerStatCodes.PLAYER_RESISTANCE;
            }

            DamageSourceTags? tags = game is { EntityTagRegistry: not null }
                ? _tags.GetValue(game, currentGame => new DamageSourceTags(currentGame))
                : null;
            return (tags is not null && attacker.Tags.Overlaps(tags.Mechanical)) ||
                attacker.Properties?.Attributes?["isMechanical"].AsBool() == true
                ? PlayerStatCodes.MECHANICAL_RESISTANCE
                : tags is not null && attacker.Tags.Overlaps(tags.RustCreature)
                ? PlayerStatCodes.RUSTED_RESISTANCE
                : tags is not null && attacker.Tags.Overlaps(tags.Animal) ? PlayerStatCodes.ANIMAL_RESISTANCE : null;
        }

        internal static string? GetTypeResistance(EnumDamageType damageType)
        {
            return damageType switch
            {
                EnumDamageType.Acid => PlayerStatCodes.ACID_RESISTANCE,
                EnumDamageType.BluntAttack => PlayerStatCodes.BLUDGEONING_RESISTANCE,
                EnumDamageType.Crushing => PlayerStatCodes.CRUSHING_RESISTANCE,
                EnumDamageType.Electricity => PlayerStatCodes.ELECTRICITY_RESISTANCE,
                EnumDamageType.Fire => PlayerStatCodes.FIRE_RESISTANCE,
                EnumDamageType.Frost => PlayerStatCodes.FROST_RESISTANCE,
                EnumDamageType.Gravity => PlayerStatCodes.GRAVITY_RESISTANCE,
                EnumDamageType.Heat => PlayerStatCodes.HEAT_RESISTANCE,
                EnumDamageType.Hunger => PlayerStatCodes.HUNGER_DAMAGE_RESISTANCE,
                EnumDamageType.Injury => PlayerStatCodes.INJURY_RESISTANCE,
                EnumDamageType.PiercingAttack => PlayerStatCodes.PIERCING_RESISTANCE,
                EnumDamageType.Poison => PlayerStatCodes.POISON_RESISTANCE,
                EnumDamageType.SlashingAttack => PlayerStatCodes.SLASHING_RESISTANCE,
                EnumDamageType.Suffocation => PlayerStatCodes.SUFFOCATION_RESISTANCE,
                _ => null
            };
        }

        private static float RemainingDamage(EntityPlayer player, string? stat)
        {
            return stat is null
                ? 1f
                : 1f - Math.Clamp(PlayerStatHooks.ReadStat(player.Stats, stat) - 1f, MINIMUM_RESISTANCE - 1f, MAXIMUM_RESISTANCE - 1f);
        }
    }
}
