namespace AttributesLib.API
{
    /// <summary>A named modifier to a player's effective character attribute.</summary>
    /// <param name="Attribute">The attribute code.</param>
    /// <param name="Source">The stable source key used to set the contribution.</param>
    /// <param name="Value">The modifier value contributed by the source.</param>
    /// <param name="Persistent">Whether the game saves this modifier with the player.</param>
    /// <param name="Category">Optional category for removing related effects together.</param>
    /// <param name="RemainingSeconds">Remaining lifetime for a timed modifier; null for permanent modifiers.</param>
    /// <param name="EffectId">Stable ID for removing a timed effect instance.</param>
    public sealed record CharacterAttributeModifier(
        string Attribute,
        string Source,
        float Value,
        bool Persistent,
        string? Category = null,
        double? RemainingSeconds = null,
        string? EffectId = null);
}
