using System;
using System.Collections.Generic;
using System.Linq;

using AttributesLib.API;
using AttributesLib.Exceptions;

namespace AttributesLib.Interactions
{
    internal sealed class AttributeInteractionRegistry : IAttributeInteractionRegistry
    {
        private readonly Dictionary<string, AttributeInteractionDefinition> _definitions = new(StringComparer.Ordinal);
        internal IEnumerable<AttributeInteractionDefinition> Definitions => _definitions.Values;
        private bool _locked;

        public void Register(AttributeInteractionDefinition definition)
        {
            ArgumentNullException.ThrowIfNull(definition);
            if (_locked)
            {
                throw new RegistryLockedException("Interaction registration has closed.");
            }

            if (!_definitions.TryAdd(definition.Code, definition))
            {
                throw new InvalidOperationException($"Interaction '{definition.Code}' is already registered.");
            }
        }

        public bool TryGet(string code, out AttributeInteractionDefinition? definition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            return _definitions.TryGetValue(code, out definition);
        }

        public IReadOnlyList<AttributeInteractionDefinition> GetForTrigger(string trigger)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(trigger);
            return [.. _definitions.Values.Where(definition => definition.Trigger == trigger)
                .OrderByDescending(definition => definition.Priority)
                .ThenBy(definition => definition.Code, StringComparer.Ordinal)];
        }

        internal void Lock() => _locked = true;
    }
}