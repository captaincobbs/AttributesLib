using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Serialization;

namespace AttributesLib.Registry
{
    internal sealed class AttributeSerializerRegistry : IAttributeSerializerRegistry
    {
        private readonly Dictionary<Type, IAttributeSerializer> serializers = [];

        public void Register<T>(IAttributeSerializer<T> serializer)
        {
            ArgumentNullException.ThrowIfNull(serializer);

            if (!serializers.TryAdd(typeof(T), serializer))
            {
                throw new InvalidOperationException($"A serializer for {typeof(T)} is already registered.");
            }
        }

        public bool Contains(Type type) => serializers.ContainsKey(type);

        public IAttributeSerializer Get(Type type)
        {
            if (serializers.TryGetValue(type, out IAttributeSerializer? serializer))
            {
                return serializer;
            }

            throw new KeyNotFoundException($"No serializer registered for {type}.");
        }

        public IAttributeSerializer<T> Get<T>() => (IAttributeSerializer<T>)Get(typeof(T));

        public bool TryGet(Type type, out IAttributeSerializer? serializer) => serializers.TryGetValue(type, out serializer);

        public bool TryGet<T>(out IAttributeSerializer<T>? serializer)
        {
            if (serializers.TryGetValue(typeof(T), out IAttributeSerializer? existing) &&
                existing is IAttributeSerializer<T> typed)
            {
                serializer = typed;
                return true;
            }

            serializer = null;
            return false;
        }
    }
}
