using AttributesLib.Definitions;

namespace AttributesLib.Modifiers
{
    public sealed record AttributeModifier<T>(string Source, AttributeOperation Operation, T Value, int Priority = 0);
}
