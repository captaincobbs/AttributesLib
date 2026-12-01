using System.Collections.Generic;

namespace AttributesLib.API
{
    /// <summary>Supplies the durability stat codes for a collectible in place of the default tool and weapon categories.</summary>
    public interface IPlayerDurabilityStats
    {
        IReadOnlyList<string?> DurabilityStatCodes { get; }
    }
}
