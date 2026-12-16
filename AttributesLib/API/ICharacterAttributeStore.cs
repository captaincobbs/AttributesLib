using System.Collections.Generic;

namespace AttributesLib.API
{
    public interface ICharacterAttributeStore
    {
        float GetEffective(string code);
        IReadOnlyList<CharacterAttributeModifier> GetModifiers(string code) => System.Array.Empty<CharacterAttributeModifier>();
        void SetModifier(string code, string source, float value);
        void SetModifier(string code, string source, float value, bool persistent);
        bool RemoveModifier(string code, string source);
    }
}
