namespace AttributesLib.API
{
    /// <summary>An attribute modifier currently active on an entity.</summary>
    /// <param name="Id">Stable ID for this active instance, unique on the target entity.</param>
    /// <param name="Attribute">The attribute code modified by this effect.</param>
    /// <param name="Source">The caller-provided display/source name.</param>
    /// <param name="Category">The caller-provided removal category.</param>
    /// <param name="Value">The modifier value.</param>
    /// <param name="RemainingSeconds">Time remaining before expiry, or null for a permanent effect.</param>
    public sealed record ActiveCharacterEffect(
        string Id,
        string Attribute,
        string Source,
        string Category,
        float Value,
        double? RemainingSeconds);
}
