using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Requirements;

using Newtonsoft.Json.Linq;

namespace AttributesLib.Interactions
{
    /// <summary>A validated numeric expression. Evaluation never writes attribute data.</summary>
    public sealed class AttributeExpression
    {
        private readonly Func<Func<string, string, bool, bool, decimal>, Random, decimal> evaluate;

        private AttributeExpression(Func<Func<string, string, bool, bool, decimal>, Random, decimal> evaluate)
        {
            this.evaluate = evaluate;
        }

        public static AttributeExpression Parse(JToken expression)
        {
            ArgumentNullException.ThrowIfNull(expression);
            return new AttributeExpression(Compile(expression, 0));
        }

        public decimal Evaluate(AttributeRequirementContext context, IAttributeRegistry registry, Random? random = null)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(registry);
            return Evaluate((target, code, character, baseValue) => Read(context, registry, target, code, character, baseValue), random ?? Random.Shared);
        }

        internal decimal Evaluate(Func<string, string, bool, bool, decimal> read, Random random)
        {
            return evaluate(read, random);
        }

        internal static decimal Read(AttributeRequirementContext context, IAttributeRegistry registry, string target, string code, bool character, bool baseValue)
        {
            if (character)
            {
                if (context.TryGetCharacter(target, out ICharacterAttributeStore? store) && store is not null)
                {
                    return Number(store.GetEffective(code));
                }
            }
            else if (context.TryGetStore(target, out IAttributeStore? store) && store is not null &&
                registry.TryGet(code, out IAttributeDefinition? definition) && definition is not null && (definition.Targets & store.Target) != 0)
            {
                return Number(definition.ReadRequirementValue(store, baseValue));
            }

            throw new InvalidOperationException($"Unavailable expression reference '{target}/{code}'.");
        }

        internal static decimal Number(object? value)
        {
            return value switch
            {
                int integer => integer,
                long integer => integer,
                float number when float.IsFinite(number) => (decimal)number,
                double number when double.IsFinite(number) => (decimal)number,
                decimal number => number,
                _ => throw new ArgumentException("Expected a finite numeric value.")
            };
        }

        private static Func<Func<string, string, bool, bool, decimal>, Random, decimal> Compile(JToken token, int depth)
        {
            if (depth >= 32)
            {
                throw new ArgumentException("Expression nesting exceeds 32.");
            }

            if (token.Type is JTokenType.Integer or JTokenType.Float)
            {
                decimal value = token.Value<decimal>();
                return (_, _) => value;
            }

            if (token is not JObject expression)
            {
                throw new ArgumentException("Expected a number or expression object.");
            }

            if (expression["target"] is not null)
            {
                string target = ActionParameters.String(expression, "target");
                bool character = expression["characterStat"] is not null;
                string code = ActionParameters.String(expression, character ? "characterStat" : "attribute");
                ActionParameters.Fields(expression, "target", character ? "characterStat" : "attribute", "useBaseValue");
                if (expression["useBaseValue"] is JToken baseToken && (baseToken.Type != JTokenType.Boolean || character))
                {
                    throw new ArgumentException("useBaseValue is only available for attribute references.");
                }

                bool baseValue = expression.Value<bool?>("useBaseValue") ?? false;
                return (read, _) => read(target, code, character, baseValue);
            }

            ActionParameters.Fields(expression, "op", "args");
            string operation = ActionParameters.String(expression, "op");
            int count = operation == "clamp" ? 3 : 2;
            if (operation is not ("add" or "subtract" or "multiply" or "divide" or "min" or "max" or "clamp" or "random") ||
                expression["args"] is not JArray arguments || arguments.Count != count)
            {
                throw new ArgumentException($"Invalid expression operation or argument count: '{operation}'.");
            }

            Func<Func<string, string, bool, bool, decimal>, Random, decimal> left = Compile(arguments[0], depth + 1);
            Func<Func<string, string, bool, bool, decimal>, Random, decimal> right = Compile(arguments[1], depth + 1);
            Func<Func<string, string, bool, bool, decimal>, Random, decimal>? upper = count == 3 ? Compile(arguments[2], depth + 1) : null;
            return (read, random) =>
            {
                decimal first = left(read, random);
                decimal second = right(read, random);
                return operation switch
                {
                    "add" => first + second,
                    "subtract" => first - second,
                    "multiply" => first * second,
                    "divide" => first / second,
                    "min" => Math.Min(first, second),
                    "max" => Math.Max(first, second),
                    "clamp" => Math.Clamp(first, second, upper!(read, random)),
                    "random" when first <= second => first + (second - first) * (decimal)random.NextDouble(),
                    _ => throw new ArgumentException("Random minimum exceeds maximum.")
                };
            };
        }
    }

    internal static class ActionParameters
    {
        internal static string String(JObject parameters, string name)
        {
            if (parameters[name]?.Type != JTokenType.String || string.IsNullOrWhiteSpace(parameters.Value<string>(name)))
            {
                throw new ArgumentException($"Expected a nonempty '{name}' string.");
            }

            return parameters.Value<string>(name)!;
        }

        internal static void Fields(JObject parameters, params string[] allowed)
        {
            foreach (JProperty property in parameters.Properties())
            {
                if (Array.IndexOf(allowed, property.Name) < 0)
                {
                    throw new ArgumentException($"Unknown action/expression field '{property.Name}'.");
                }
            }
        }

        internal static JToken Required(JObject parameters, string name)
        {
            return parameters[name] ?? throw new ArgumentException($"Missing '{name}'.");
        }
    }
}
