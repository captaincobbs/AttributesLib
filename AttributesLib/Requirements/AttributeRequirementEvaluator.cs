using System;
using System.Collections.Generic;
using System.Linq;

using AttributesLib.API;

using Newtonsoft.Json.Linq;

namespace AttributesLib.Requirements
{
    public sealed class AttributeRequirementEvaluator
    {
        private readonly IAttributeRegistry registry;
        private readonly ModRequirementEvaluator mods;
        private readonly Dictionary<string, Func<AttributeRequirementContext, JToken?, bool>> predicates = new(StringComparer.Ordinal);

        public AttributeRequirementEvaluator(IAttributeRegistry registry, ModRequirementEvaluator mods)
        {
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
            this.mods = mods ?? throw new ArgumentNullException(nameof(mods));
        }

        public void RegisterPredicate(string code, Func<AttributeRequirementContext, JToken?, bool> predicate)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            ArgumentNullException.ThrowIfNull(predicate);
            if (BuiltInRequirementPredicates.Contains(code) || !predicates.TryAdd(code, predicate))
            {
                throw new InvalidOperationException($"Requirement predicate '{code}' is already registered.");
            }
        }

        public bool Matches(AttributeRequirementGroup group, AttributeRequirementContext context)
        {
            ArgumentNullException.ThrowIfNull(group);
            ArgumentNullException.ThrowIfNull(context);
            if (group.AllOf is null || group.NoneOf is null)
            {
                return false;
            }

            if (group.RequiresMods is not null && !mods.Matches(group.RequiresMods))
            {
                return false;
            }

            // A missing target or invalid requirement also fails under noneOf.
            bool?[] all = [.. group.AllOf.Select(requirement => Evaluate(requirement, context))];
            bool?[]? any = group.AnyOf?.Select(requirement => Evaluate(requirement, context)).ToArray();
            bool?[] none = [.. group.NoneOf.Select(requirement => Evaluate(requirement, context))];
            if (all.Any(result => result is null) || any?.Any(result => result is null) == true || none.Any(result => result is null))
            {
                return false;
            }

            return all.All(result => result == true) && (any is null || any.Any(result => result == true)) && none.All(result => result == false);
        }

        public bool Matches(AttributeRequirement requirement, AttributeRequirementContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return Evaluate(requirement, context) == true;
        }

        private bool? Evaluate(AttributeRequirement requirement, AttributeRequirementContext context)
        {
            if (requirement is null || !Enum.IsDefined(requirement.Comparison))
            {
                return null;
            }

            int selectors = (requirement.Attribute is null ? 0 : 1) +
                (requirement.CharacterStat is null ? 0 : 1) + (requirement.Predicate is null ? 0 : 1);
            if (selectors != 1)
            {
                return null;
            }

            if (requirement.Predicate is string predicateCode)
            {
                if (BuiltInRequirementPredicates.TryEvaluate(predicateCode, requirement, context, out bool? result))
                {
                    return result;
                }

                return predicates.TryGetValue(predicateCode, out Func<AttributeRequirementContext, JToken?, bool>? predicate) ? predicate(context, requirement.Value) : null;
            }

            if (string.IsNullOrWhiteSpace(requirement.Target))
            {
                return null;
            }

            if (requirement.CharacterStat is string stat)
            {
                if (string.IsNullOrWhiteSpace(stat) || requirement.Comparison == AttributeComparison.Exists ||
                    requirement.UseBaseValue || !context.TryGetCharacter(requirement.Target, out ICharacterAttributeStore? character) || character is null)
                {
                    return null;
                }

                return Compare(character.GetEffective(stat), requirement.Value, requirement.Comparison);
            }

            if (requirement.Attribute is not string attribute || !registry.TryGet(attribute, out IAttributeDefinition? definition) || definition is null ||
                !context.TryGetStore(requirement.Target, out IAttributeStore? store) || store is null || (store.Target & definition.Targets) == 0)
            {
                return null;
            }

            if (requirement.Comparison == AttributeComparison.Exists)
            {
                return store.Contains(definition.Code);
            }

            object? value = definition.ReadRequirementValue(store, requirement.UseBaseValue);
            return Compare(value, requirement.Value, requirement.Comparison);
        }

        internal static bool? Compare(object? actual, JToken? expected, AttributeComparison comparison)
        {
            if (actual is null || expected is null)
            {
                return null;
            }

            int order;
            if (actual is int or long or float or double or decimal)
            {
                if (expected.Type is not (JTokenType.Integer or JTokenType.Float))
                {
                    return null;
                }

                try
                {
                    // Decimal preserves exact comparisons for Int64 values.
                    decimal left = Convert.ToDecimal(actual, System.Globalization.CultureInfo.InvariantCulture);
                    decimal right = expected.Value<decimal>();
                    order = left.CompareTo(right);
                }
                catch (Exception exception) when (exception is OverflowException or FormatException or InvalidCastException)
                {
                    return null;
                }
            }
            else if (actual is bool boolean && expected.Type == JTokenType.Boolean)
            {
                if (comparison is not (AttributeComparison.Equals or AttributeComparison.NotEquals))
                {
                    return null;
                }
                order = boolean.CompareTo(expected.Value<bool>());
            }
            else if (actual is string text && expected.Type == JTokenType.String)
            {
                if (comparison is not (AttributeComparison.Equals or AttributeComparison.NotEquals))
                {
                    return null;
                }
                order = StringComparer.Ordinal.Compare(text, expected.Value<string>());
            }
            else
            {
                return null;
            }

            return comparison switch
            {
                AttributeComparison.Equals => order == 0,
                AttributeComparison.NotEquals => order != 0,
                AttributeComparison.GreaterThan => order > 0,
                AttributeComparison.GreaterThanOrEqual => order >= 0,
                AttributeComparison.LessThan => order < 0,
                AttributeComparison.LessThanOrEqual => order <= 0,
                _ => null
            };
        }
    }
}