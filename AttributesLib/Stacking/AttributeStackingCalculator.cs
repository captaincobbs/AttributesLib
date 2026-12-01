using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Transfers;

namespace AttributesLib.Stacking
{
    internal static class AttributeStackingCalculator
    {
        internal static bool TryMerge<T>(AttributeDefinition<T> definition, IAttributeStore destination, IAttributeStore source, IAttributeStore result, int destinationQuantity, int movedQuantity)
        {
            if (destination.Contains(definition.Code) && !destination.TryGetStored(definition, out _) || source.Contains(definition.Code) && !source.TryGetStored(definition, out _))
            {
                return false;
            }

            T left = destination.Get(definition);
            T right = source.Get(definition);
            T merged = left;
            if (definition.StackingPolicy == AttributeStackingPolicy.Ignore)
            {
                return true;
            }

            if (!EqualityComparer<T>.Default.Equals(left, right))
            {
                switch (definition.StackingPolicy)
                {
                    case AttributeStackingPolicy.RequireEqual:
                        return false;
                    case AttributeStackingPolicy.Custom:
                        merged = definition.CustomStacking!(new(left, right, destinationQuantity, movedQuantity));
                        break;
                    case AttributeStackingPolicy.WeightedAverage:
                    case AttributeStackingPolicy.Highest:
                    case AttributeStackingPolicy.Lowest:
                        if (!TryNumeric(definition.StackingPolicy, left, right, destinationQuantity, movedQuantity, out merged))
                        {
                            return false;
                        }
                        break;
                    default:
                        return false;
                }
            }

            if (!definition.IsValid(merged) || merged is float single && !float.IsFinite(single) || merged is double floating && !double.IsFinite(floating))
            {
                return false;
            }

            if (destination.Contains(definition.Code) || source.Contains(definition.Code))
            {
                result.Set(definition, merged);
            }

            return true;
        }

        private static bool TryNumeric<T>(AttributeStackingPolicy policy, T left, T right, int destinationQuantity, int movedQuantity, out T value)
        {
            AttributeTransferPolicy transferPolicy = policy switch
            {
                AttributeStackingPolicy.WeightedAverage => AttributeTransferPolicy.WeightedAverage,
                AttributeStackingPolicy.Highest => AttributeTransferPolicy.Highest,
                _ => AttributeTransferPolicy.Lowest
            };
            if (policy == AttributeStackingPolicy.WeightedAverage)
            {
                decimal totalQuantity = (decimal)destinationQuantity + movedQuantity;
                if (left is int firstInteger && right is int secondInteger)
                {
                    value = (T)(object)(int)(((decimal)firstInteger * destinationQuantity + (decimal)secondInteger * movedQuantity) / totalQuantity);
                    return true;
                }
                if (left is long firstLong && right is long secondLong)
                {
                    value = (T)(object)(long)(((decimal)firstLong * destinationQuantity + (decimal)secondLong * movedQuantity) / totalQuantity);
                    return true;
                }
            }

            object? result = (left, right) switch
            {
                (int a, int b) => AttributeTransferCalculator.CalculateNumeric([(a, destinationQuantity), (b, movedQuantity)], transferPolicy),
                (long a, long b) => AttributeTransferCalculator.CalculateNumeric([(a, destinationQuantity), (b, movedQuantity)], transferPolicy),
                (float a, float b) => AttributeTransferCalculator.CalculateNumeric([(a, destinationQuantity), (b, movedQuantity)], transferPolicy),
                (double a, double b) => AttributeTransferCalculator.CalculateNumeric([(a, destinationQuantity), (b, movedQuantity)], transferPolicy),
                _ => null
            };
            if (result is T typed)
            {
                value = typed;
                return true;
            }

            value = left;
            return false;
        }
    }
}

