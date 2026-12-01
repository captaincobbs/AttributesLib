using System.Collections.Generic;

namespace AttributesLib.Requirements
{
    public sealed record AttributeRequirementGroup
    {
        public IReadOnlyList<AttributeRequirement> AllOf { get; init; } = [];
        public IReadOnlyList<AttributeRequirement>? AnyOf { get; init; }
        public IReadOnlyList<AttributeRequirement> NoneOf { get; init; } = [];
        public ModRequirement? RequiresMods { get; init; }
    }
}
