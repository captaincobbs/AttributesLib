using System;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Serialization
{
    public interface IAttributeSerializer
    {
        Type ValueType { get; }
        IAttribute Serialize(object value);
        object Deserialize(IAttribute attribute);
    }

    public interface IAttributeSerializer<T> : IAttributeSerializer
    {
        IAttribute Serialize(T value);
        new T Deserialize(IAttribute attribute);
    }
}
