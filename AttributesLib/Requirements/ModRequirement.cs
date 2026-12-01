namespace AttributesLib.Requirements
{
    public sealed class ModRequirement
    {
        public string[] AllOf { get; init; } = [];
        public string[]? AnyOf { get; init; }
        public string[] NoneOf { get; init; } = [];
    }
}

