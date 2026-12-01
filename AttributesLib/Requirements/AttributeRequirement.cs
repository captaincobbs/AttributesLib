using Newtonsoft.Json.Linq;

namespace AttributesLib.Requirements
{
    public sealed record AttributeRequirement
    {
        public string Target { get; init; } = "actor";
        public string? Attribute { get; init; }
        public string? CharacterStat { get; init; }
        public string? Predicate { get; init; }
        public AttributeComparison Comparison { get; init; }
        public JToken? Value { get; init; }
        public bool UseBaseValue { get; init; }
    }
}
