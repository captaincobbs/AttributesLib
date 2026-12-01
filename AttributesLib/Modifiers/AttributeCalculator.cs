using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using AttributesLib.Definitions;

namespace AttributesLib.Modifiers
{
    public static class AttributeCalculator
    {
        public static T CalculateNumeric<T>(T baseValue, IEnumerable<AttributeModifier<T>> modifiers) where T : INumber<T>
        {
            List<AttributeModifier<T>> sorted = [.. modifiers.OrderBy(m => m.Priority).ThenBy(modifier => modifier.Source, StringComparer.Ordinal)];
            List<Exception> exceptions = [];

            foreach (AttributeOperation operation in Enum.GetValues<AttributeOperation>())
            {
                T totalModifier = T.Zero;
                foreach (AttributeModifier<T> modifier in sorted)
                {
                    if (modifier.Operation != operation)
                    {
                        continue;
                    }

                    switch (operation)
                    {
                        case AttributeOperation.Replace:
                            baseValue = modifier.Value;
                            break;
                        case AttributeOperation.Add:
                            baseValue += modifier.Value;
                            break;
                        case AttributeOperation.Multiply:
                            baseValue *= modifier.Value;
                            break;
                        case AttributeOperation.Percent:
                            totalModifier += modifier.Value;
                            break;
                        case AttributeOperation.Minimum:
                            baseValue = Min(baseValue, modifier.Value);
                            break;
                        case AttributeOperation.Maximum:
                            baseValue = Max(baseValue, modifier.Value);
                            break;
                        default:
                            exceptions.Add(new InvalidOperationException($"Cannot perform {nameof(operation)} on {nameof(T)} as modifier {modifier.Source} requests"));
                            continue;
                    }
                }

                if (operation == AttributeOperation.Percent)
                {
                    baseValue *= T.One + totalModifier;
                }
            }

            if (exceptions.Count > 0)
            {
                throw new AggregateException(exceptions);
            }

            return baseValue;
        }

        public static bool CalculatorBoolean(bool baseValue, IEnumerable<AttributeModifier<bool>> modifiers)
        {
            List<AttributeModifier<bool>> sorted = [.. modifiers.OrderBy(m => m.Priority)];
            List<Exception> exceptions = [];

            foreach (AttributeOperation operation in Enum.GetValues<AttributeOperation>())
            {
                foreach (AttributeModifier<bool> modifier in sorted)
                {
                    if (modifier.Operation != operation)
                    {
                        continue;
                    }

                    switch (operation)
                    {
                        case AttributeOperation.Replace:
                            baseValue = modifier.Value;
                            break;
                        case AttributeOperation.And:
                            baseValue = baseValue && modifier.Value;
                            break;
                        case AttributeOperation.Or:
                            baseValue = baseValue || modifier.Value;
                            break;
                        default:
                            exceptions.Add(new InvalidOperationException($"Cannot perform {nameof(operation)} on bool as modifier {modifier.Source} requests"));
                            continue;
                    }
                }
            }

            if (exceptions.Count > 0)
            {
                throw new AggregateException(exceptions);
            }

            return baseValue;
        }

        public static T CalculateReplacement<T>(T baseValue, IEnumerable<AttributeModifier<T>> modifiers)
        {
            List<AttributeModifier<T>> sorted = [.. modifiers.OrderBy(m => m.Priority)];
            List<Exception> exceptions = [];

            foreach (AttributeModifier<T> modifier in sorted)
            {
                if (modifier.Operation != AttributeOperation.Replace)
                {
                    exceptions.Add(new InvalidOperationException($"Cannot perform {nameof(modifier.Operation)} on {nameof(T)} as modifier {modifier.Source} requests"));
                    continue;
                }

                baseValue = modifier.Value;
            }

            if (exceptions.Count > 0)
            {
                throw new AggregateException(exceptions);
            }

            return baseValue;
        }

        private static T Min<T>(T baseValue, T value) where T : INumber<T> => baseValue < value ? baseValue : value;
        private static T Max<T>(T baseValue, T value) where T : INumber<T> => baseValue > value ? baseValue : value;
    }
}
