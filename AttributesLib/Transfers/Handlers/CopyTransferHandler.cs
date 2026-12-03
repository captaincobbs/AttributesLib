using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;

namespace AttributesLib.Transfers.Handlers
{
    internal sealed class CopyTransferHandler<T> : IAttributeTransferHandler<T>
    {
        public Type ValueType => typeof(T);

        public T Calculate(IReadOnlyList<(T Value, double Weight)> inputs, AttributeTransferPolicy policy)
        {
            return policy != AttributeTransferPolicy.Copy
                ? throw new NotSupportedException($"Policy {policy} is unsupported for {typeof(T)}.")
                : inputs[0].Value;
        }
    }
}
