using System;

namespace AttributesLib.API
{
    /// <summary>A named timed or permanent modifier applied to a player's character attribute.</summary>
    /// <param name="Attribute">The modified attribute code.</param>
    /// <param name="Source">The stable source identifier.</param>
    /// <param name="Category">The removal category.</param>
    /// <param name="Value">The modifier value.</param>
    /// <param name="DurationSeconds">Duration in seconds, or null to create a permanent effect.</param>
    /// <param name="StackingPolicy">How a matching effect is updated.</param>
    public sealed record CharacterEffectDefinition(
        string Attribute,
        string Source,
        string Category,
        float Value,
        double? DurationSeconds,
        CharacterEffectStackingPolicy StackingPolicy = CharacterEffectStackingPolicy.RefreshDuration)
    {
        /// <summary>Creates a permanent categorized modifier using the same stacking and removal behavior as timed effects.</summary>
        public static CharacterEffectDefinition Permanent(
            string attribute,
            string source,
            string category,
            float value,
            CharacterEffectStackingPolicy stackingPolicy = CharacterEffectStackingPolicy.RefreshDuration)
            => new(attribute, source, category, value, null, stackingPolicy);

        internal void Validate()
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(Attribute);
            ArgumentException.ThrowIfNullOrWhiteSpace(Source);
            ArgumentException.ThrowIfNullOrWhiteSpace(Category);
            if (!float.IsFinite(Value))
            {
                throw new ArgumentOutOfRangeException(nameof(Value));
            }

            if (DurationSeconds is double duration && (!double.IsFinite(duration) || duration <= 0d))
            {
                throw new ArgumentOutOfRangeException(nameof(DurationSeconds), "Effect duration must be a finite positive number of seconds, or null for a permanent effect.");
            }

            if (!Enum.IsDefined(StackingPolicy))
            {
                throw new ArgumentOutOfRangeException(nameof(StackingPolicy));
            }
        }
    }
}
