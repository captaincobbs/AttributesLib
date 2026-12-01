using System.Collections.Generic;

using AttributesLib.Definitions;

namespace AttributesLib.API
{
    public interface IAttributeRegistry
    {
        void Register<T>(AttributeDefinition<T> definition);
        bool Contains(string code);
        bool TryGet(string code, out IAttributeDefinition? definition);
        bool TryGet<T>(string code, out AttributeDefinition<T>? definition);
        IReadOnlyCollection<IAttributeDefinition> Definitions { get; }
    }
}