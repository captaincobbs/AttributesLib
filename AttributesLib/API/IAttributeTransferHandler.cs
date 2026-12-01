using System;
using System.Collections.Generic;

using AttributesLib.Definitions;

namespace AttributesLib.API
{
    public interface IAttributeTransferHandler
    {
        Type ValueType { get; }
    }

    public interface IAttributeTransferHandler<T> : IAttributeTransferHandler
    {
        T Calculate(IReadOnlyList<(T Value, double Weight)> inputs, AttributeTransferPolicy policy);
    }
}