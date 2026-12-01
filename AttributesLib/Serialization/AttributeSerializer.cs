using System;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Serialization
{
    public sealed class AttributeSerializer<T>(Func<T, IAttribute> serialize, Func<IAttribute, T> deserialize) : IAttributeSerializer<T>
    {
        public Type ValueType => typeof(T);

        public IAttribute Serialize(T value) => serialize(value);
        public T Deserialize(IAttribute attribute) => deserialize(attribute);
        IAttribute IAttributeSerializer.Serialize(object value) => Serialize((T)value);
        object IAttributeSerializer.Deserialize(IAttribute attribute) => Deserialize(attribute)!;
    }
}
