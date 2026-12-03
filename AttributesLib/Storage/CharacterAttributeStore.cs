using System;
using System.Collections.Generic;

using AttributesLib.API;

using Vintagestory.API.Common;

namespace AttributesLib.Storage
{
    public sealed class CharacterAttributeStore : ICharacterAttributeStore
    {
        private readonly EntityStats _stats;

        public CharacterAttributeStore(EntityStats stats)
        {
            this._stats = stats ?? throw new ArgumentNullException(nameof(stats));
        }

        public float GetEffective(string code)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            return _stats.GetBlended(code);
        }

        public void SetModifier(string code, string source, float value) => SetModifier(code, source, value, persistent: true);

        public void SetModifier(string code, string source, float value, bool persistent)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            ArgumentException.ThrowIfNullOrWhiteSpace(source);
            if (!float.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _stats.Set(code, source, value, persistent);
        }

        public bool RemoveModifier(string code, string source)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            ArgumentException.ThrowIfNullOrWhiteSpace(source);
            foreach (KeyValuePair<string, EntityFloatStats> entry in _stats)
            {
                if (entry.Key == code && entry.Value.ValuesByKey.ContainsKey(source))
                {
                    _stats.Remove(code, source);
                    return true;
                }
            }

            return false;
        }
    }
}

