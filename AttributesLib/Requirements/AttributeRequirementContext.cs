using System;
using System.Collections.Generic;

using AttributesLib.API;

using Vintagestory.API.Common;

namespace AttributesLib.Requirements
{
    public sealed class AttributeRequirementContext
    {
        public EntityAgent? Actor { get; }

        public AttributeRequirementContext(EntityAgent? actor = null)
        {
            Actor = actor;
        }

        private readonly Dictionary<string, IAttributeStore> stores = new(StringComparer.Ordinal);
        private readonly Dictionary<string, ICharacterAttributeStore> characters = new(StringComparer.Ordinal);

        public AttributeRequirementContext AddStore(string target, IAttributeStore store)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(target);
            ArgumentNullException.ThrowIfNull(store);
            stores.Add(target, store);
            return this;
        }

        public AttributeRequirementContext AddCharacter(string target, ICharacterAttributeStore store)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(target);
            ArgumentNullException.ThrowIfNull(store);
            characters.Add(target, store);
            return this;
        }

        public bool TryGetStore(string target, out IAttributeStore? store) => stores.TryGetValue(target, out store);
        public bool TryGetCharacter(string target, out ICharacterAttributeStore? store) => characters.TryGetValue(target, out store);
    }
}