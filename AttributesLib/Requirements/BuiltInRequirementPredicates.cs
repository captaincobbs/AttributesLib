using System;
using System.Collections.Generic;
using System.IO.Enumeration;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace AttributesLib.Requirements
{
    internal static class BuiltInRequirementPredicates
    {
        private const string Prefix = "attributeslib:";
        private static readonly Dictionary<string, System.Func<AttributeRequirementContext, string, object?>> Values = new(StringComparer.Ordinal)
        {
            ["item-code"] = (context, target) => context.GetItemSlot(target)?.Itemstack?.Collectible?.Code?.ToString(),
            ["item-domain"] = (context, target) => context.GetItemSlot(target)?.Itemstack?.Collectible?.Code?.Domain,
            ["item-type"] = (context, target) => context.GetItemSlot(target)?.Itemstack?.Class.ToString(),
            ["item-quantity"] = (context, target) => context.GetItemSlot(target)?.StackSize,
            ["item-empty"] = (context, target) => context.GetItemSlot(target)?.Empty,
            ["item-tool"] = (context, target) => ReadTool(context.GetItemSlot(target)),
            ["item-durability"] = (context, target) => ReadDurability(context.GetItemSlot(target)?.Itemstack),
            ["item-temperature"] = (context, target) => ReadItemTemperature(context, target),
            ["item-freshness"] = (context, target) => ReadFreshness(context, target),
            ["food-category"] = (context, target) => ReadFoodCategory(context, target),
            ["block-code"] = (context, target) => target == "block" ? context.Block?.Code?.ToString() : null,
            ["block-material"] = (context, target) => target == "block" ? context.Block?.BlockMaterial.ToString() : null,
            ["entity-code"] = (context, target) => context.GetEntity(target)?.Code?.ToString(),
            ["entity-generation"] = (context, target) => context.GetEntity(target)?.WatchedAttributes?.GetInt("generation"),
            ["entity-alive"] = (context, target) => context.GetEntity(target)?.Alive,
            ["character-class"] = (context, target) => (context.GetEntity(target) as EntityPlayer)?.WatchedAttributes.GetString("characterClass"),
            ["game-mode"] = (context, target) => (context.GetEntity(target) as EntityPlayer)?.Player?.WorldData?.CurrentGameMode.ToString(),
            ["sneaking"] = (context, target) => (context.GetEntity(target) as EntityAgent)?.ServerControls?.Sneak,
            ["hour-of-day"] = (context, target) => context.GetEntity(target)?.World?.Calendar?.HourOfDay,
            ["ambient-temperature"] = (context, target) => ReadAmbientTemperature(context, target),
            ["underground"] = (context, target) => ReadUnderground(context, target),
            ["indoors"] = (context, target) => ReadIndoors(context, target)
        };

        internal static bool Contains(string code)
        {
            return code.StartsWith(Prefix, StringComparison.Ordinal) &&
                (Values.ContainsKey(code[Prefix.Length..]) || code is Prefix + "item-tag" or Prefix + "block-tag" or Prefix + "entity-tag");
        }

        internal static bool TryEvaluate(string code, AttributeRequirement requirement, AttributeRequirementContext context, out bool? result)
        {
            result = null;
            if (!Contains(code))
            {
                return false;
            }

            if (requirement.UseBaseValue || string.IsNullOrWhiteSpace(requirement.Target))
            {
                return true;
            }

            string name = code[Prefix.Length..];
            try
            {
                if (Values.TryGetValue(name, out System.Func<AttributeRequirementContext, string, object?>? read))
                {
                    object? actual = read(context, requirement.Target);
                    result = name is "item-code" or "block-code" or "entity-code"
                        ? CompareCode(actual as string, requirement.Value, requirement.Comparison)
                        : AttributeRequirementEvaluator.Compare(actual, requirement.Value, requirement.Comparison);
                }
                else if (requirement.Value?.Type == JTokenType.String &&
                    requirement.Value.Value<string>() is { Length: > 0 } tag &&
                    (requirement.Comparison is AttributeComparison.Equals or AttributeComparison.NotEquals))
                {
                    bool? present = HasTag(name, context, requirement.Target, tag);
                    result = requirement.Comparison == AttributeComparison.NotEquals ? !present : present;
                }
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or ArithmeticException)
            {
                // An unavailable value cannot satisfy a negated requirement.
            }

            return true;
        }

        private static bool? CompareCode(string? actual, JToken? value, AttributeComparison comparison)
        {
            if (actual is null || value?.Type != JTokenType.String ||
                value.Value<string>() is not { Length: > 0 } pattern || !IsQualifiedPattern(pattern) ||
                comparison is not (AttributeComparison.Equals or AttributeComparison.NotEquals))
            {
                return null;
            }

            bool matches = FileSystemName.MatchesSimpleExpression(pattern, actual, ignoreCase: false);
            return comparison == AttributeComparison.Equals ? matches : !matches;
        }

        private static bool IsQualifiedPattern(string pattern)
        {
            int separator = pattern.IndexOf(':');
            if (separator <= 0 || separator == pattern.Length - 1 || pattern.IndexOf(':', separator + 1) >= 0)
            {
                return false;
            }

            foreach (char character in pattern)
            {
                if (char.IsWhiteSpace(character) || char.IsControl(character))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool? HasTag(string name, AttributeRequirementContext context, string target, string tag)
        {
            if (name == "entity-tag")
            {
                Entity? entity = context.GetEntity(target);
                ITagRegistry<TagSetFast>? registry = entity?.Api?.EntityTagRegistry;
                if (entity is null || registry is null)
                {
                    return null;
                }

                registry.TryCreateTagSet(out TagSetFast expected, new[] { tag }.AsSpan());
                return expected.IsEmpty ? null : entity.Tags.Overlaps(expected);
            }

            bool isBlock = name == "block-tag";
            ItemStack? stack = isBlock
                ? target == "block" && context.Block is { } block ? new ItemStack(block) : null
                : context.GetItemSlot(target)?.Itemstack;
            ITagRegistry<TagSet>? collectibleRegistry = context.Actor?.Api?.CollectibleTagRegistry;
            if (stack?.Collectible is not { } collectible || collectibleRegistry is null)
            {
                return null;
            }

            collectibleRegistry.TryCreateTagSet(out TagSet expectedCollectible, new[] { tag }.AsSpan());
            return expectedCollectible.IsEmpty ? null : collectible.GetTags(stack.Clone()).Overlaps(expectedCollectible);
        }

        private static string? ReadTool(ItemSlot? slot)
        {
            return slot?.Itemstack?.Collectible?.GetTool(new DummySlot(slot.Itemstack.Clone()))?.ToString();
        }

        private static int? ReadDurability(ItemStack? stack)
        {
            if (stack?.Collectible is not { } collectible)
            {
                return null;
            }

            ItemStack copy = stack.Clone();
            return collectible.GetMaxDurability(copy) > 0 ? collectible.GetRemainingDurability(copy) : null;
        }

        private static float? ReadItemTemperature(AttributeRequirementContext context, string target)
        {
            ItemStack? stack = context.GetItemSlot(target)?.Itemstack;
            return context.Actor?.World is { } world ? stack?.Collectible?.GetTemperature(world, stack.Clone()) : null;
        }

        private static float? ReadFreshness(AttributeRequirementContext context, string target)
        {
            ItemStack? stack = context.GetItemSlot(target)?.Itemstack;
            if (context.Actor?.World is not { } world || stack?.Collectible is not { } collectible ||
                collectible.GetTransitionableProperties(world, stack.Clone(), null) is not { } transitions)
            {
                return null;
            }

            int index = Array.FindIndex(transitions, transition => transition?.Type == EnumTransitionType.Perish);
            if (index < 0)
            {
                return null;
            }

            if (stack.Attributes.GetTreeAttribute("transitionstate") is not { } state)
            {
                return 1;
            }

            if (state["freshHours"] is not FloatArrayAttribute { value: { } fresh } ||
                state["transitionedHours"] is not FloatArrayAttribute { value: { } elapsed } ||
                index >= fresh.Length || index >= elapsed.Length ||
                !float.IsFinite(fresh[index]) || !float.IsFinite(elapsed[index]))
            {
                return null;
            }

            return fresh[index] <= 0 ? 0 : Math.Clamp(1 - elapsed[index] / fresh[index], 0, 1);
        }

        private static string? ReadFoodCategory(AttributeRequirementContext context, string target)
        {
            ItemStack? stack = context.GetItemSlot(target)?.Itemstack;
            return context.Actor?.World is { } world
                ? stack?.Collectible?.GetNutritionProperties(world, stack.Clone(), context.Actor)?.FoodCategory.ToString()
                : null;
        }

        private static float? ReadAmbientTemperature(AttributeRequirementContext context, string target)
        {
            Entity? entity = context.GetEntity(target);
            return entity?.World?.BlockAccessor.GetClimateAt(entity.Pos.AsBlockPos, EnumGetClimateMode.NowValues)?.Temperature;
        }

        private static bool? ReadUnderground(AttributeRequirementContext context, string target)
        {
            Entity? entity = context.GetEntity(target);
            if (entity?.World is not { } world || world.BlockAccessor.GetChunkAtBlockPos(entity.Pos.AsBlockPos) is null)
            {
                return null;
            }

            return entity.Pos.Y < world.SeaLevel && world.BlockAccessor.GetLightLevel(entity.Pos.AsBlockPos, EnumLightLevelType.OnlySunLight) == 0;
        }

        private static bool? ReadIndoors(AttributeRequirementContext context, string target)
        {
            Entity? entity = context.GetEntity(target);
            Room? room = entity?.Api?.ModLoader?.GetModSystem<RoomRegistry>()?.GetRoomForPosition(entity.Pos.AsBlockPos);
            return room is null || room.AnyChunkUnloaded != 0 ? null : room.ExitCount == 0;
        }
    }
}