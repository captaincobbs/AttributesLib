using System;
using System.Collections.Generic;

namespace AttributesLib.Modifiers
{
    public sealed class AttributeModifierCollection<T>
    {
        private readonly Dictionary<string, AttributeModifier<T>> _modifiers = new(StringComparer.Ordinal);
        public IReadOnlyCollection<AttributeModifier<T>> Modifiers => _modifiers.Values;

        public void Set(AttributeModifier<T> modifier)
        {
            ArgumentNullException.ThrowIfNull(modifier);
            _modifiers[modifier.Source] = modifier;
        }
        public bool Remove(string source) => _modifiers.Remove(source);
        public bool Contains(string source) => _modifiers.ContainsKey(source);
        public void Clear() => _modifiers.Clear();
    }
}
