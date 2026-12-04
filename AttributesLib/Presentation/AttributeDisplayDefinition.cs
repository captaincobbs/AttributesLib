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
        public int Precision { get; init; } = 2;
        public string? Unit { get; init; }
        public string? Color { get; init; }
        public IReadOnlyList<AttributeDisplayColorRule> ColorRules { get; init; } = [];
        public bool HideDefault { get; init; } = true;
        public bool HideAbsent { get; init; } = true;
        public bool UseBaseValue { get; init; }
        public bool ValueOnly { get; init; }
        public bool ValueFirst { get; init; }
        public bool ExtraInfoOnly { get; init; }
        public string? Source { get; init; }
        public string? SourceAttribute { get; init; }
        public bool LocalizeValue { get; init; }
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
