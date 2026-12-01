using System.Collections.Generic;

using AttributesLib.Interactions;

namespace AttributesLib.API
{
    public interface IAttributeInteractionRegistry
    {
        void Register(AttributeInteractionDefinition definition);
        bool TryGet(string code, out AttributeInteractionDefinition? definition);
        IReadOnlyList<AttributeInteractionDefinition> GetForTrigger(string trigger);
    }
}