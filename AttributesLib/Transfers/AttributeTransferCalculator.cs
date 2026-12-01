using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using AttributesLib.Definitions;

namespace AttributesLib.Transfers
{
    public static class AttributeTransferCalculator
    {
        public static T CalculateNumeric<T>(IReadOnlyList<(T Value, double Weight)> inputs, AttributeTransferPolicy policy) where T : INumber<T>
        {
            if (inputs.Count == 0)
            {
                throw new ArgumentException("At least one input is required.", nameof(inputs));
            }

            foreach ((T value, double weight) in inputs)
            {
                if (!T.IsFinite(value) || !double.IsFinite(weight) || weight <= 0d)
                {
                    throw new ArgumentOutOfRangeException(nameof(inputs), "Values must be finite and weights positive and finite.");
                }
            }

            return policy switch
            {
                AttributeTransferPolicy.Copy => inputs[0].Value,
                AttributeTransferPolicy.Sum => CalculateSum(inputs),
                AttributeTransferPolicy.Average => CalculateAverage(inputs),
                AttributeTransferPolicy.WeightedAverage => CalculateWeightedAverage(inputs),
                AttributeTransferPolicy.Highest => inputs.Max(input => input.Value)!,
                AttributeTransferPolicy.Lowest => inputs.Min(input => input.Value)!,
                _ => throw new NotSupportedException($"Unsupported numeric transfer policy: {policy}")
            };
        }

        private static T CalculateSum<T>(IReadOnlyList<(T Value, double Weight)> inputs) where T : INumber<T>
        {
            T total = T.Zero;
            foreach ((T Value, double Weight) in inputs)
            {
                total = checked(total + Value);
            }

            return total;
        }

        private static T CalculateAverage<T>(IReadOnlyList<(T Value, double Weight)> inputs) where T : INumber<T>
        {
            return CalculateSum(inputs) / T.CreateChecked(inputs.Count);
        }

        private static T CalculateWeightedAverage<T>(IReadOnlyList<(T Value, double Weight)> inputs) where T : INumber<T>
        {
            double total = 0;
            double totalWeight = 0;
            foreach ((T Value, double Weight) in inputs)
            {
                total += double.CreateChecked(Value) * Weight;
                totalWeight += Weight;
            }

            if (!double.IsFinite(totalWeight) || totalWeight <= 0)
            {
                throw new InvalidOperationException("Invalid total input weight.");
            }

            double average = total / totalWeight;
            if (!double.IsFinite(average))
            {
                throw new OverflowException("Weighted average is not finite.");
            }
            return T.CreateChecked(average);
        }
    }
}

