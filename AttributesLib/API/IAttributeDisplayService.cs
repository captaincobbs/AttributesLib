using System.Collections.Generic;

using AttributesLib.Presentation;

namespace AttributesLib.API
{
    public interface IAttributeDisplayService
    {
        void Register(AttributeDisplayDefinition definition);
        IReadOnlyCollection<AttributeDisplayDefinition> Definitions { get; }
        IReadOnlyList<AttributeDisplayLine> GetLines(params IAttributeStore[] stores);
        string GetText(bool includeDescriptions, params IAttributeStore[] stores);
    }
}