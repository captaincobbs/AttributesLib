using System;
using System.Collections.Generic;
using System.Linq;

using AttributesLib.API;
using AttributesLib.Effects;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    public sealed class CharacterAttributeStore : ICharacterAttributeStore
    {
        private const string ATTRIBUTES_ROOT_KEY = "attributeslib";
        private const string MODIFIER_STORAGE_KEY = "characterModifiers";
        private readonly Entity? _entity;
        private readonly EntityStats _stats;

        public CharacterAttributeStore(Entity entity)
        {
            _entity = entity ?? throw new ArgumentNullException(nameof(entity));
            _stats = entity.Stats;
        }

        public CharacterAttributeStore(EntityStats stats)
        {
            _stats = stats ?? throw new ArgumentNullException(nameof(stats));
        }

        public float GetEffective(string code)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            code = NormalizeCode(code);
            return _stats.GetBlended(code);
        }

        public IReadOnlyList<CharacterAttributeModifier> GetModifiers(string code)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            code = NormalizeCode(code);
            Dictionary<string, CharacterAttributeModifier> modifiers = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, EntityFloatStats> entry in _stats)
            {
                if (entry.Key != code)
                {
                    continue;
                }

                foreach ((string source, EntityStat<float> value) in entry.Value.ValuesByKey)
                {
                    if (!source.StartsWith("attributeslib:effect/", StringComparison.Ordinal) &&
                        (_entity is null || !CharacterEffectService.TryGetDetails(_entity, source, out _)))
                    {
                        modifiers[source] = new CharacterAttributeModifier(code, source, value.Value, value.Persistent);
                    }
                }

                break;
            }

            ITreeAttribute? stored = _entity?.WatchedAttributes.GetTreeAttribute(ATTRIBUTES_ROOT_KEY)?.GetTreeAttribute(MODIFIER_STORAGE_KEY)?.GetTreeAttribute(code);
            if (stored is TreeAttribute modifierTree)
            {
                foreach (KeyValuePair<string, IAttribute> entry in modifierTree)
                {
                    if (entry.Value is ITreeAttribute record && float.IsFinite(record.GetFloat("value")))
                    {
                        modifiers[entry.Key] = new CharacterAttributeModifier(code, entry.Key,
                            record.GetFloat("value"), record.GetBool("persistent", true));
                    }
                }
            }

            foreach (CharacterAttributeModifier effect in _entity is null ? [] : CharacterEffectService.GetModifiers(_entity, code))
            {
                modifiers[$"{effect.EffectId}"] = effect;
            }

            return Array.AsReadOnly(modifiers.Values
                .OrderBy(modifier => modifier.Value)
                .ThenBy(modifier => modifier.Source, StringComparer.Ordinal)
                .ToArray());
        }

        public IReadOnlyCollection<string> GetAttributeCodes()
        {
            HashSet<string> codes = _stats.Select(entry => entry.Key).ToHashSet(StringComparer.Ordinal);
            ITreeAttribute? stored = _entity?.WatchedAttributes.GetTreeAttribute(ATTRIBUTES_ROOT_KEY)?.GetTreeAttribute(MODIFIER_STORAGE_KEY);
            if (stored is TreeAttribute tree)
            {
                foreach (KeyValuePair<string, IAttribute> entry in tree)
                {
                    if (entry.Value is ITreeAttribute)
                    {
                        codes.Add(entry.Key);
                    }
                }
            }

            if (_entity is not null)
            {
                codes.UnionWith(CharacterEffectService.GetAttributeCodes(_entity));
            }
            return codes;
        }

        internal void SyncModifiersToClient()
        {
            if (_entity is null)
            {
                return;
            }

            ITreeAttribute? root = _entity.WatchedAttributes.GetTreeAttribute(ATTRIBUTES_ROOT_KEY);
            ITreeAttribute? modifierStore = root?.GetTreeAttribute(MODIFIER_STORAGE_KEY);
            HashSet<(string Attribute, string Source)> current = [];
            bool changed = false;

            foreach (KeyValuePair<string, EntityFloatStats> stat in _stats)
            {
                foreach ((string source, EntityStat<float> value) in stat.Value.ValuesByKey)
                {
                    if (source.StartsWith("attributeslib:effect/", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    current.Add((stat.Key, source));
                    ITreeAttribute record = (modifierStore ??= GetOrCreateModifierStore())
                        .GetOrAddTreeAttribute(stat.Key).GetOrAddTreeAttribute(source);
                    if (record.GetFloat("value", float.NaN) != value.Value || record.GetBool("persistent", !value.Persistent) != value.Persistent)
                    {
                        record.SetFloat("value", value.Value);
                        record.SetBool("persistent", value.Persistent);
                        changed = true;
                    }
                }
            }

            if (modifierStore is TreeAttribute tree)
            {
                foreach ((string code, IAttribute attribute) in tree.ToArray())
                {
                    if (attribute is not ITreeAttribute sources)
                    {
                        continue;
                    }

                    if (sources is not TreeAttribute sourceTree)
                    {
                        continue;
                    }

                    foreach (string source in sourceTree.Select(pair => pair.Key).ToArray())
                    {
                        if (!current.Contains((code, source)))
                        {
                            sources.RemoveAttribute(source);
                            changed = true;
                        }
                    }

                    if (sources.Count == 0)
                    {
                        tree.RemoveAttribute(code);
                        changed = true;
                    }
                }

                if (tree.Count == 0)
                {
                    root!.RemoveAttribute(MODIFIER_STORAGE_KEY);
                }
            }

            if (changed)
            {
                _entity.WatchedAttributes.MarkPathDirty(ATTRIBUTES_ROOT_KEY);
            }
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

            code = NormalizeCode(code);
            _stats.Set(code, source, value, persistent);
            if (_entity is null)
            {
                return;
            }

            ITreeAttribute modifier = GetOrCreateModifierStore()
                .GetOrAddTreeAttribute(code).GetOrAddTreeAttribute(source);
            modifier.SetFloat("value", value);
            modifier.SetBool("persistent", persistent);
            _entity.WatchedAttributes.MarkPathDirty(ATTRIBUTES_ROOT_KEY);
            RefreshPlayerStats();
        }

        public bool RemoveModifier(string code, string source)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            ArgumentException.ThrowIfNullOrWhiteSpace(source);
            code = NormalizeCode(code);
            bool removed = false;
            foreach (KeyValuePair<string, EntityFloatStats> entry in _stats)
            {
                if (entry.Key == code && entry.Value.ValuesByKey.ContainsKey(source))
                {
                    _stats.Remove(code, source);
                    removed = true;
                    break;
                }
            }

            ITreeAttribute? root = _entity?.WatchedAttributes.GetTreeAttribute(ATTRIBUTES_ROOT_KEY);
            ITreeAttribute? modifierStore = root?.GetTreeAttribute(MODIFIER_STORAGE_KEY);
            ITreeAttribute? modifiers = modifierStore?.GetTreeAttribute(code);
            if (modifiers?.HasAttribute(source) == true)
            {
                modifiers.RemoveAttribute(source);
                removed = true;
                if (modifiers.Count == 0)
                {
                    modifierStore!.RemoveAttribute(code);
                }

                if (modifierStore!.Count == 0)
                {
                    root!.RemoveAttribute(MODIFIER_STORAGE_KEY);
                }

                _entity!.WatchedAttributes.MarkPathDirty(ATTRIBUTES_ROOT_KEY);
            }

            if (removed)
            {
                RefreshPlayerStats();
            }

            return removed;
        }

        private string NormalizeCode(string code)
        {
            string? existing = _stats.Select(entry => entry.Key)
                .FirstOrDefault(candidate => string.Equals(candidate, code, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                return existing;
            }

            ITreeAttribute? stored = _entity?.WatchedAttributes.GetTreeAttribute(ATTRIBUTES_ROOT_KEY)?
                .GetTreeAttribute(MODIFIER_STORAGE_KEY);
            existing = stored?.FirstOrDefault(entry => string.Equals(entry.Key, code, StringComparison.OrdinalIgnoreCase)).Key;
            if (existing is not null)
            {
                return existing;
            }

            return _entity is null
                ? code
                : CharacterEffectService.GetAttributeCodes(_entity)
                    .FirstOrDefault(candidate => string.Equals(candidate, code, StringComparison.OrdinalIgnoreCase)) ?? code;
        }

        private void RefreshPlayerStats()
        {
            if (_entity is EntityPlayer { Player: Vintagestory.API.Server.IServerPlayer player })
            {
                AttributesLib.PlayerStats.PlayerStatHandler.Refresh(player);
            }
        }

        private ITreeAttribute GetOrCreateModifierStore()
        {
            ITreeAttribute root = _entity!.WatchedAttributes.GetOrAddTreeAttribute(ATTRIBUTES_ROOT_KEY);
            root.SetInt("version", 1);
            return root.GetOrAddTreeAttribute(MODIFIER_STORAGE_KEY);
        }
    }
}
