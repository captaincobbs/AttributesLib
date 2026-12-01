using System;
using System.Collections.Generic;

namespace AttributesLib.Modifiers
{
    public sealed class AttributeModifierCollection<T>
    {
        private readonly Dictionary<string, AttributeModifier<T>> modifiers = new(StringComparer.Ordinal);
        public IReadOnlyCollection<AttributeModifier<T>> Modifiers => modifiers.Values;

        public void Set(AttributeModifier<T> modifier) => modifiers[modifier.Source] = modifier;
        public bool Remove(string source) => modifiers.Remove(source);
        public bool Contains(string source) => modifiers.ContainsKey(source);
        public void Clear() => modifiers.Clear();
    }
}
