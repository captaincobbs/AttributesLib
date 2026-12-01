using System.Collections.Generic;

using AttributesLib.Definitions;
using AttributesLib.Modifiers;

namespace AttributesLib.API
{
    public interface IAttributeModifierStore
    {
        void SetModifier<T>(AttributeDefinition<T> definition, AttributeModifier<T> modifier);
        bool RemoveModifier<T>(AttributeDefinition<T> definition, string source);
        IReadOnlyCollection<AttributeModifier<T>> GetModifiers<T>(AttributeDefinition<T> definition);
    }
}