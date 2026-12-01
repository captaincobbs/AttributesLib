using System;
using System.Collections.Generic;
using System.Linq;

using AttributesLib.API;
using AttributesLib.Exceptions;

namespace AttributesLib.Interactions
{
    internal sealed class AttributeInteractionRegistry : IAttributeInteractionRegistry
    {
        private readonly Dictionary<string, AttributeInteractionDefinition> definitions = new(StringComparer.Ordinal);
        internal IEnumerable<AttributeInteractionDefinition> Definitions => definitions.Values;
        private bool locked;

        public void Register(AttributeInteractionDefinition definition)
        {
            ArgumentNullException.ThrowIfNull(definition);
            if (locked)
            {
                throw new RegistryLockedException("Interaction registration has closed.");
            }

            if (!definitions.TryAdd(definition.Code, definition))
            {
                throw new InvalidOperationException($"Interaction '{definition.Code}' is already registered.");
            }
        }

        public bool TryGet(string code, out AttributeInteractionDefinition? definition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            return definitions.TryGetValue(code, out definition);
        }

        public IReadOnlyList<AttributeInteractionDefinition> GetForTrigger(string trigger)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(trigger);
            return [.. definitions.Values.Where(definition => definition.Trigger == trigger)
                .OrderByDescending(definition => definition.Priority)
                .ThenBy(definition => definition.Code, StringComparer.Ordinal)];
        }

        internal void Lock()
        {
            locked = true;
        }
    }
}