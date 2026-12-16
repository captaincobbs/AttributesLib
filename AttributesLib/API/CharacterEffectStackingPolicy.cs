namespace AttributesLib.API
{
    /// <summary>Determines how a new character effect interacts with a matching active effect.</summary>
    public enum CharacterEffectStackingPolicy
    {
        /// <summary>Replace the value and restart a timed effect; a permanent matching effect remains permanent.</summary>
        RefreshDuration,

        /// <summary>Replace the value and add duration to a timed effect; a permanent matching effect remains permanent.</summary>
        AddDuration,

        /// <summary>Replace an existing effect only when the new value has greater magnitude.</summary>
        ReplaceIfStronger,

        /// <summary>Replace an existing effect only when the new value has lower magnitude.</summary>
        ReplaceIfWeaker,

        /// <summary>Keep this application as a separately tracked instance.</summary>
        Independent
    }
}
