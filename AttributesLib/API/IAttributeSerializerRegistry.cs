using System;

using AttributesLib.Serialization;

namespace AttributesLib.API
{
    public interface IAttributeSerializerRegistry
    {
        void Register<T>(IAttributeSerializer<T> serializer);
        bool Contains(Type type);
        IAttributeSerializer<T> Get<T>();
        IAttributeSerializer Get(Type type);
        bool TryGet<T>(out IAttributeSerializer<T>? serializer);
        bool TryGet(Type type, out IAttributeSerializer? serializer);
    }
}