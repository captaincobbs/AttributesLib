using System;
using System.Collections.Generic;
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
        internal const float MinimumResistance = 0f;
        internal const float MaximumResistance = 2f;
        private static readonly HashSet<string> ResistanceStats = GetResistanceStats();

        internal static bool IsResistanceStat(string code) => ResistanceStats.Contains(code);

        private static HashSet<string> GetResistanceStats()
        {
            HashSet<string> stats =
            [
                PlayerStatCodes.DamageResistance, PlayerStatCodes.AnimalResistance, PlayerStatCodes.PlayerResistance,
                PlayerStatCodes.BeeResistance, PlayerStatCodes.RustedResistance, PlayerStatCodes.MechanicalResistance,
                PlayerStatCodes.LandingDamageResistance, PlayerStatCodes.FallingBlockResistance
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

        private static readonly ConditionalWeakTable<ICoreAPI, DamageSourceTags> Tags = [];
        private static void Prefix(EntityBehaviorHealth __instance, DamageSource? damageSource, ref float damage)
        {
            if (__instance.entity is not EntityPlayer player || player.Stats is null || player.World?.Side != EnumAppSide.Server || !GameHooks.TryGet(player.World, out _) || !(damage > 0f) || damageSource is null || damageSource.Type == EnumDamageType.Heal)
            {
                return;
            }

            damage *= RemainingDamage(player, PlayerStatCodes.DamageResistance);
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
                { Source: EnumDamageSource.Fall, Type: EnumDamageType.Gravity } => PlayerStatCodes.LandingDamageResistance,
                { Type: EnumDamageType.Crushing, SourceEntity: EntityBlockFalling } => PlayerStatCodes.FallingBlockResistance,
                { Source: EnumDamageSource.Block, Type: EnumDamageType.Crushing, SourceBlock: not null, SourcePos: not null }
                    => PlayerStatCodes.FallingBlockResistance,
                _ => null
            };
        }

        private static string? GetSourceResistance(DamageSource damageSource, ICoreAPI? game)
        {
            Entity? attacker = damageSource.GetCauseEntity();
            if (attacker is EntityBeeMob || damageSource.SourceEntity is EntityBeeMob)
            {
                return PlayerStatCodes.BeeResistance;
            }

            if (attacker is null)
            {
                return null;
            }

            if (attacker is EntityPlayer)
            {
                return PlayerStatCodes.PlayerResistance;
            }

            DamageSourceTags? tags = game is { EntityTagRegistry: not null }
                ? Tags.GetValue(game, currentGame => new DamageSourceTags(currentGame))
                : null;
            if ((tags is not null && attacker.Tags.Overlaps(tags.Mechanical)) ||
                attacker.Properties?.Attributes?["isMechanical"].AsBool() == true)
            {
                return PlayerStatCodes.MechanicalResistance;
            }

            if (tags is not null && attacker.Tags.Overlaps(tags.RustCreature))
            {
                return PlayerStatCodes.RustedResistance;
            }

            if (tags is not null && attacker.Tags.Overlaps(tags.Animal))
            {
                return PlayerStatCodes.AnimalResistance;
            }

            return null;
        }

        internal static string? GetTypeResistance(EnumDamageType damageType)
        {
            return damageType switch
            {
                EnumDamageType.Acid => PlayerStatCodes.AcidResistance,
                EnumDamageType.BluntAttack => PlayerStatCodes.BludgeoningResistance,
                EnumDamageType.Crushing => PlayerStatCodes.CrushingResistance,
                EnumDamageType.Electricity => PlayerStatCodes.ElectricityResistance,
                EnumDamageType.Fire => PlayerStatCodes.FireResistance,
                EnumDamageType.Frost => PlayerStatCodes.FrostResistance,
                EnumDamageType.Gravity => PlayerStatCodes.GravityResistance,
                EnumDamageType.Heat => PlayerStatCodes.HeatResistance,
                EnumDamageType.Hunger => PlayerStatCodes.HungerDamageResistance,
                EnumDamageType.Injury => PlayerStatCodes.InjuryResistance,
                EnumDamageType.PiercingAttack => PlayerStatCodes.PiercingResistance,
                EnumDamageType.Poison => PlayerStatCodes.PoisonResistance,
                EnumDamageType.SlashingAttack => PlayerStatCodes.SlashingResistance,
                EnumDamageType.Suffocation => PlayerStatCodes.SuffocationResistance,
                _ => null
            };
        }

        private static float RemainingDamage(EntityPlayer player, string? stat)
        {
            if (stat is null)
            {
                return 1f;
            }

            return 1f - Math.Clamp(PlayerStatHooks.ReadStat(player.Stats, stat) - 1f, MinimumResistance - 1f, MaximumResistance - 1f);
        }
    }
}
