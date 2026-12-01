using System;

using AttributesLib.API;
using AttributesLib.Definitions;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal abstract class AttributeStore : IAttributeStore
    {
        protected IAttributeRegistry Registry { get; }
        public abstract AttributeTarget Target { get; }
        protected AttributeStore(IAttributeRegistry registry)
        {
            Registry = registry;
        }

        public T Get<T>(AttributeDefinition<T> definition) => TryGet(definition, out T value) ? value : definition.DefaultValue;

        public bool TryGet<T>(AttributeDefinition<T> definition, out T value)
        {
            ValidateDefinition(definition);
            if (TryGetStored(definition, out value) || TryGetInherited(definition, out value))
            {
                return true;
            }

            value = definition.DefaultValue;
            return false;
        }

        public bool TryGetStored<T>(AttributeDefinition<T> definition, out T value)
        {
            ValidateDefinition(definition);
            if (TryRead(definition.Code, out value) && definition.IsValid(value))
            {
                return true;
            }

            value = definition.DefaultValue;
            return false;
        }

        public bool TryGetInherited<T>(AttributeDefinition<T> definition, out T value)
        {
            ValidateDefinition(definition);
            return JsonAttributeDefaults.TryRead(GetDefinitionAttributes(), definition, out value);
        }

        protected virtual JsonObject? GetDefinitionAttributes() => null;

        public void Set<T>(AttributeDefinition<T> definition, T value)
        {
            ValidateDefinition(definition);
            if (!definition.IsValid(value))
            {
                throw new ArgumentException($"Invalid value for '{definition.Code}'.");
            }

            Write(definition.Code, value);
            OnChanged(definition.Code);
        }

        protected abstract bool TryRead<T>(string code, out T value);
        protected abstract void Write<T>(string code, T value);
        public abstract bool Contains(string code);
        public abstract bool Remove(string code);
        protected void ValidateDefinition<T>(AttributeDefinition<T> definition)
        {
            ArgumentNullException.ThrowIfNull(definition);
            if (!Registry.TryGet(definition.Code, out AttributeDefinition<T>? registered) || !ReferenceEquals(definition, registered))
            {
                throw new InvalidOperationException($"Attribute '{definition.Code}' is not registered with this definition");
            }

            if ((definition.Targets & Target) == 0)
            {
                throw new InvalidOperationException($"Attribute '{definition.Code}' cannot be used on {Target}.");
            }
        }

        protected virtual void OnChanged(string code) { }
    }
}


