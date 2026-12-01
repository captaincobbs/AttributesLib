using System;
using System.Collections.Generic;
using System.Numerics;

using AttributesLib.API;
using AttributesLib.Definitions;

namespace AttributesLib.Transfers.Handlers
{
    internal sealed class NumericTransferHandler<T> : IAttributeTransferHandler<T> where T : INumber<T>
    {
        public Type ValueType => typeof(T);

        public T Calculate(IReadOnlyList<(T Value, double Weight)> inputs, AttributeTransferPolicy policy)
        {
            return AttributeTransferCalculator.CalculateNumeric(inputs, policy);
        }
    }
}
