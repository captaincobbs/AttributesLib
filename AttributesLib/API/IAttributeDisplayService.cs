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
        /// <summary>Formats a numeric value using an attribute's registered display metadata when present.</summary>
        string FormatValue(string attribute, decimal value, bool signed = false, bool applyValueOffset = false);
        /// <summary>Formats a trait-menu entry using the registered template, or a default signed-value/name form.</summary>
        string FormatTraitText(string attribute, decimal value);
    }
}
