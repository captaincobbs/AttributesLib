using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;

namespace AttributesLib.Presentation
{
    public enum AttributeDisplayFormat
    {
        Number,
        Percentage,
        SignedPercentage,
        Multiplier,
        RelativeMultiplier,
        Boolean,
        Duration,
        Temperature,
        Text,
        SignedNumber,
        ReductionPercentage
    }

    public enum AttributeRoundingMethod
    {
        Truncate,
        ToEven,
        AwayFromZero,
        Ceiling,
        Floor
    }

    public sealed record AttributeDisplayColorRule(string Color, decimal? Minimum = null, decimal? Maximum = null);

    public sealed record AttributeDisplayContext(IAttributeDefinition Definition, IAttributeStore Store, object Value);

    /// <summary>Optional, client-facing metadata; no effect on attribute storage or gameplay.</summary>
    public sealed record AttributeDisplayDefinition(string Attribute, string Name)
    {
        public string? Description { get; init; }
        public string? Category { get; init; }
        public int CategoryOrder { get; init; }
        public int Order { get; init; }
        public AttributeDisplayFormat Format { get; init; } = AttributeDisplayFormat.Number;
        /// <summary>Optional format used for the effective aggregate shown in the status panel.</summary>
        public AttributeDisplayFormat? TotalFormat { get; init; }
        public int Precision { get; init; } = 2;
        public AttributeRoundingMethod RoundingMethod { get; init; } = AttributeRoundingMethod.Truncate;
        public string? Unit { get; init; }
        public string? Color { get; init; }
        public IReadOnlyList<AttributeDisplayColorRule> ColorRules { get; init; } = [];
        public bool HideDefault { get; init; } = true;
        public bool HideAbsent { get; init; } = true;
        /// <summary>Whether the attribute gets its own row in the character status panel.</summary>
        public bool ShowInStatusPanel { get; init; } = true;
        public bool UseBaseValue { get; init; }
        public bool ValueOnly { get; init; }
        public bool ValueFirst { get; init; }
        public bool ExtraInfoOnly { get; init; }
        public string? Source { get; init; }
        public string? SourceAttribute { get; init; }
        public bool LocalizeValue { get; init; }
        /// <summary>Numeric amount removed from an effective value before formatting (commonly 1 for multipliers).</summary>
        public decimal ValueOffset { get; init; }
        /// <summary>Whether this attribute should request an icon popup from a compatible HUD integration.</summary>
        public bool ShowPopup { get; init; }
        /// <summary>Optional icon asset path for compatible HUD integrations.</summary>
        public string? PopupIcon { get; init; }
        /// <summary>Optional trait-menu text template. {x} is replaced with the formatted value.</summary>
        public string? TraitTextTemplate { get; init; }
        public string? TrueText { get; init; }
        public string? FalseText { get; init; }
        public decimal? MinimumVisible { get; init; }
        public decimal? MaximumVisible { get; init; }
        public AttributeTarget Targets { get; init; } = AttributeTarget.All;
        /// <summary>Optional C# visibility rule. Must be read-only and safe on the tooltip rendering thread.</summary>
        public Func<AttributeDisplayContext, bool>? VisibleWhen { get; init; }
        /// <summary>Optional C# formatter returning plain text, not VTML.</summary>
        public Func<AttributeDisplayContext, string>? Formatter { get; init; }
    }

    public sealed record AttributeDisplayLine(string Attribute, string? Category, string Name, string Value, string? Description, string? Color, bool ValueOnly)
    {
        public bool ValueFirst { get; init; }
        public string? Source { get; init; }
    }
}
