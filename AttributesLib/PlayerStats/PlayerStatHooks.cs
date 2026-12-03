using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;

using AttributesLib.API;
using AttributesLib.Lifecycle;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats
{
    internal static class PlayerStatHooks
    {
        private sealed class DurabilityTags(ICoreAPI api)
        {
            internal readonly TagSet Tool = GetTag(api, "tool");
            internal readonly TagSet Weapon = GetTag(api, "weapon");

            private static TagSet GetTag(ICoreAPI api, string name)
            {
                api.CollectibleTagRegistry.TryCreateTagSet(out TagSet tag, [name]);
                return tag;
            }
        }

        private static readonly ConditionalWeakTable<ICoreAPI, DurabilityTags> _tags = [];

        [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.DamageItem), [typeof(IWorldAccessor), typeof(Entity), typeof(ItemSlot), typeof(int), typeof(bool)])]
        internal static class DurabilityPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(CollectibleObject __instance, IWorldAccessor __0, Entity? __1, ItemSlot __2, ref int __3)
            {
                if (__3 <= 0 || __1 is not EntityPlayer player || !IsActive(player, __0) ||
                    !ReferenceEquals(__2?.Itemstack?.Collectible, __instance))
                {
                    return;
                }

                double multiplier = GetDurabilityMultiplier(player, __instance);
                if (multiplier != 1d)
                {
                    __3 = ScaleDurability(__0.Rand, __3, multiplier);
                }
            }
        }

        [HarmonyPatch(typeof(EntityBehaviorBreathe), nameof(EntityBehaviorBreathe.Initialize))]
        internal static class BreathInitializePatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(EntityBehaviorBreathe __instance, JsonObject __1)
            {
                if (__instance.entity is EntityPlayer player && player.World?.Side == EnumAppSide.Server)
                {
                    PlayerBreathCapacity.Initialize(__instance, player, __1);
                }
            }
        }

        [HarmonyPatch(typeof(EntityBehaviorBreathe), nameof(EntityBehaviorBreathe.OnGameTick))]
        internal static class BreathTickPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(EntityBehaviorBreathe __instance)
            {
                if (__instance.entity is EntityPlayer player && IsActive(player, player.World))
                {
                    PlayerBreathCapacity.Refresh(__instance, player);
                }
            }
        }

        private static bool IsActive(EntityPlayer player, IWorldAccessor? world)
        {
            return player.Stats is not null && world?.Side == EnumAppSide.Server &&
                ReferenceEquals(player.World, world) && GameHooks.TryGet(world, out _);
        }

        private static double GetDurabilityMultiplier(EntityPlayer player, CollectibleObject collectible)
        {
            IEnumerable<IPlayerDurabilityStats> sources = collectible.CollectibleBehaviors.OfType<IPlayerDurabilityStats>();
            if (sources.FirstOrDefault() is { } configured)
            {
                return CombineDurabilityStats(player.Stats, configured.DurabilityStatCodes);
            }

            if (collectible is not Item)
            {
                return 1d;
            }

            DurabilityTags? tags = player.Api is { CollectibleTagRegistry: not null } game
                ? _tags.GetValue(game, api => new DurabilityTags(api))
                : null;
            bool weapon = tags is not null && !tags.Weapon.IsEmpty && tags.Weapon.IsFullyContainedIn(collectible.Tags);
            bool taggedTool = tags is not null && !tags.Tool.IsEmpty && tags.Tool.IsFullyContainedIn(collectible.Tags);
            bool tool = taggedTool || (!weapon && collectible.Tool.HasValue);
            if (!weapon && !tool)
            {
                return 1d;
            }

            double multiplier = ReadStat(player.Stats, PlayerStatCodes.GLOBAL_DURABILITY_LOSS);
            if (tool)
            {
                multiplier += (double)ReadStat(player.Stats, PlayerStatCodes.TOOL_DURABILITY_LOSS) - 1d;
            }

            if (weapon)
            {
                multiplier += (double)ReadStat(player.Stats, PlayerStatCodes.WEAPON_DURABILITY_LOSS) - 1d;
            }

            return Math.Max(0d, multiplier);
        }

        internal static double CombineDurabilityStats(EntityStats stats, IReadOnlyList<string?> codes)
        {
            double multiplier = 1d;
            HashSet<string> seen = new(StringComparer.Ordinal);
            foreach (string? code in codes)
            {
                if (!string.IsNullOrWhiteSpace(code) && seen.Add(code))
                {
                    multiplier += (double)ReadStat(stats, code) - 1d;
                }
            }

            return Math.Max(0d, multiplier);
        }

        internal static int ScaleDurability(Random random, int amount, double multiplier)
        {
            double scaled = Math.Clamp(amount * multiplier, 0d, int.MaxValue);
            int whole = (int)Math.Floor(scaled);
            return scaled > whole && random.NextDouble() < scaled - whole ? whole + 1 : whole;
        }

        internal static float ReadStat(EntityStats stats, string code)
        {
            float value = stats.GetBlended(code);
            if (value == 1f && LegacyYieldCode(code) is { } legacyCode &&
                !stats.Any(entry => entry.Key == code && entry.Value.ValuesByKey.Count > 1))
            {
                value = stats.GetBlended(legacyCode);
                if (value == 1f && code == PlayerStatCodes.FISH_MEAT_YIELD_MUL)
                {
                    value = stats.GetBlended(PlayerStatCodes.FISHMEAT_YIELD_MUL);
                }
            }

            return float.IsFinite(value) ? value : 1f;
        }

        private static string? LegacyYieldCode(string code) => code switch
        {
            PlayerStatCodes.ANIMAL_ALL_YIELD_MUL => PlayerStatCodes.ANIMAL_ALL_YIELD,
            PlayerStatCodes.ANIMAL_BONE_YIELD_MUL => PlayerStatCodes.ANIMAL_BONE_YIELD,
            PlayerStatCodes.ANIMAL_FAT_YIELD_MUL => PlayerStatCodes.ANIMAL_FAT_YIELD,
            PlayerStatCodes.ANIMAL_HIDE_YIELD_MUL => PlayerStatCodes.ANIMAL_HIDE_YIELD,
            PlayerStatCodes.ANIMAL_MEAT_YIELD_MUL => PlayerStatCodes.ANIMAL_MEAT_YIELD,
            PlayerStatCodes.BOARD_YIELD_MUL => PlayerStatCodes.BOARD_PRODUCTION_MULTIPLIER,
            PlayerStatCodes.FISH_MEAT_YIELD_MUL => PlayerStatCodes.FISH_MEAT_YIELD,
            PlayerStatCodes.HONEYCOMB_YIELD_MUL => PlayerStatCodes.HONEYCOMB_YIELD,
            PlayerStatCodes.MECHANICAL_SALVAGE_YIELD_MUL => PlayerStatCodes.MECHANICAL_HARVEST_RATE,
            PlayerStatCodes.RUSTED_SALVAGE_YIELD_MUL => PlayerStatCodes.RUSTED_SALVAGE_YIELD,
            _ => null
        };
    }
}
