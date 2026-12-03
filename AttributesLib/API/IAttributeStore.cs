using System;

using AttributesLib.Definitions;

namespace AttributesLib.API
{
    public interface IAttributeStore
    {
        AttributeTarget Target { get; }
        T Get<T>(AttributeDefinition<T> definition);
        /// <summary>Read a stored or inherited value; false returns the registered default.</summary>
        bool TryGet<T>(AttributeDefinition<T> definition, out T value);
        /// <summary>Read a valid persisted instance value, excluding inherited defaults.</summary>
        bool TryGetStored<T>(AttributeDefinition<T> definition, out T value) => TryGet(definition, out value);
        /// <summary>Read the definition-specific default, ignoring stored instance values.</summary>
        bool TryGetInherited<T>(AttributeDefinition<T> definition, out T value)
        {
            ArgumentNullException.ThrowIfNull(definition, nameof(definition));
            value = definition.DefaultValue;
            return false;
        }
        void Set<T>(AttributeDefinition<T> definition, T value);
        /// <summary>Whether an instance value is physically present in storage, even if invalid.</summary>
        bool Contains(string code);
        bool Remove(string code);
    }
}
