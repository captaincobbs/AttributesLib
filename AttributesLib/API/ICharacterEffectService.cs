using System.Collections.Generic;

using Vintagestory.API.Common.Entities;

namespace AttributesLib.API
{
    /// <summary>Applies and manages timed or permanent categorized character modifiers.</summary>
    public interface ICharacterEffectService
    {
        string Apply(Entity target, CharacterEffectDefinition effect);
        IReadOnlyList<ActiveCharacterEffect> GetActive(Entity target);
        bool Remove(Entity target, string effectId);
        int RemoveSource(Entity target, string source);
        int RemoveCategory(Entity target, string category);
    }
}
