using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Exceptions;

namespace AttributesLib.Registry
{
    internal class AttributeRegistry : IAttributeRegistry
    {
        private bool _locked = false;

        private readonly Dictionary<string, IAttributeDefinition> definitions = new(StringComparer.Ordinal);
        public IReadOnlyCollection<IAttributeDefinition> Definitions => definitions.Values;

        public bool Contains(string code) => definitions.ContainsKey(code);

        public void Register<T>(AttributeDefinition<T> definition)
        {
            if (_locked)
            {
                throw new RegistryLockedException($"Cannot perform {nameof(Register)} since {nameof(AttributeRegistry)} is locked");
            }

            ArgumentNullException.ThrowIfNull(definition, nameof(definition));
            // Validate namespaced identifiers

            // Check for duplicates

            definitions.Add(definition.Code, definition);
        }

        public bool TryGet(string code, out IAttributeDefinition? definition) => definitions.TryGetValue(code, out definition);

        public bool TryGet<T>(string code, out AttributeDefinition<T>? definition)
        {
            definition = null;
            if (definitions.TryGetValue(code, out IAttributeDefinition? untyped) && untyped is AttributeDefinition<T> typed)
            {
                definition = typed;
                return true;
            }

            return false;
        }

        internal void Lock()
        {
            _locked = true;
        }
    }
}
