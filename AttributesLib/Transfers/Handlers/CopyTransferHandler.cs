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
            if (policy != AttributeTransferPolicy.Copy)
            {
                throw new NotSupportedException($"Policy {policy} is unsupported for {typeof(T)}.");
            }

            return inputs[0].Value;
        }
    }
}
