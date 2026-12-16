using System;
using System.Collections.Generic;
using System.Linq;

using AttributesLib.API;
using AttributesLib.PlayerStats;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace AttributesLib.Effects
{
    internal sealed class CharacterEffectService : ICharacterEffectService
    {
        internal const string ROOT_KEY = "attributeslib";
        internal const string STORAGE_KEY = "characterEffects";
        private const string MODIFIER_PREFIX = "attributeslib:effect/";
        private readonly ICoreAPI _api;

        internal CharacterEffectService(ICoreAPI api) => _api = api ?? throw new ArgumentNullException(nameof(api));

        public string Apply(Entity target, CharacterEffectDefinition effect)
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentNullException.ThrowIfNull(effect);
            effect.Validate();
            EnsureServerEntity(target);
            string? canonicalAttribute = target.Stats.Select(entry => entry.Key)
                .FirstOrDefault(code => string.Equals(code, effect.Attribute, StringComparison.OrdinalIgnoreCase));
            if (canonicalAttribute is not null && canonicalAttribute != effect.Attribute)
            {
                effect = effect with { Attribute = canonicalAttribute };
            }
            _ = GetActive(target);

            ITreeAttribute effects = GetOrCreateEffects(target);
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            KeyValuePair<string, IAttribute>? match = effect.StackingPolicy == CharacterEffectStackingPolicy.Independent
                ? null
                : FindMatch(effects, effect);

            if (match is { } existing)
            {
                ITreeAttribute entry = (ITreeAttribute)existing.Value;
                float oldValue = entry.GetFloat("value");
                long oldExpiry = entry.GetLong("expiresAt");
                if (effect.StackingPolicy == CharacterEffectStackingPolicy.ReplaceIfStronger && Math.Abs(effect.Value) <= Math.Abs(oldValue) ||
                    effect.StackingPolicy == CharacterEffectStackingPolicy.ReplaceIfWeaker && Math.Abs(effect.Value) >= Math.Abs(oldValue))
                {
                    return existing.Key;
                }

                // Permanent effects do not become timed again when a matching timed effect is refreshed.
                long expires = effect.DurationSeconds is null || oldExpiry == 0
                    ? 0
                    : effect.StackingPolicy == CharacterEffectStackingPolicy.AddDuration
                        ? Math.Max(now, oldExpiry) + DurationMilliseconds(effect.DurationSeconds.Value)
                        : now + DurationMilliseconds(effect.DurationSeconds.Value);
                Write(entry, effect, expires);
                ApplyToStats(target, existing.Key, effect.Attribute, effect.Value);
                MarkDirty(target);
                RefreshPlayerStats(target);
                return existing.Key;
            }

            string id = Guid.NewGuid().ToString("N");
            ITreeAttribute created = effects.GetOrAddTreeAttribute(id);
            Write(created, effect, Expiry(now, effect));
            ApplyToStats(target, id, effect.Attribute, effect.Value);
            MarkDirty(target);
            RefreshPlayerStats(target);
            return id;
        }

        public IReadOnlyList<ActiveCharacterEffect> GetActive(Entity target)
        {
            ArgumentNullException.ThrowIfNull(target);
            ITreeAttribute? effects = GetEffects(target);
            if (effects is null)
            {
                return [];
            }

            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            List<ActiveCharacterEffect> active = [];
            foreach ((string id, ITreeAttribute entry) in Entries(effects).ToArray())
            {
                long expiry = entry.GetLong("expiresAt");
                double? remaining = expiry == 0 ? null : (expiry - now) / 1000d;
                if (remaining is <= 0d)
                {
                    if (_api.Side == EnumAppSide.Server && ReferenceEquals(target.Api, _api))
                    {
                        Remove(target, id);
                    }

                    continue;
                }

                active.Add(new ActiveCharacterEffect(id, entry.GetString("attribute"), entry.GetString("source"),
                    entry.GetString("category"), entry.GetFloat("value"), remaining));
            }

            return active.AsReadOnly();
        }

        public bool Remove(Entity target, string effectId)
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentException.ThrowIfNullOrWhiteSpace(effectId);
            EnsureServerEntity(target);
            ITreeAttribute? effects = GetEffects(target);
            ITreeAttribute? entry = effects?.GetTreeAttribute(effectId);
            if (effects is null || entry is null)
            {
                return false;
            }

            target.Stats.Remove(entry.GetString("attribute"), ModifierKey(effectId));
            effects.RemoveAttribute(effectId);
            MarkDirty(target);
            RefreshPlayerStats(target);
            return true;
        }

        public int RemoveCategory(Entity target, string category)
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentException.ThrowIfNullOrWhiteSpace(category);
            EnsureServerEntity(target);
            ITreeAttribute? effects = GetEffects(target);
            if (effects is null)
            {
                return 0;
            }

            string[] matches = [.. Entries(effects)
                .Where(entry => string.Equals(entry.Value.GetString("category"), category, StringComparison.Ordinal))
                .Select(entry => entry.Key)];
            foreach (string id in matches)
            {
                Remove(target, id);
            }

            return matches.Length;
        }

        public int RemoveSource(Entity target, string source)
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentException.ThrowIfNullOrWhiteSpace(source);
            EnsureServerEntity(target);
            ITreeAttribute? effects = GetEffects(target);
            if (effects is null)
            {
                return 0;
            }

            string[] matches = [.. Entries(effects)
                .Where(entry => string.Equals(entry.Value.GetString("source"), source, StringComparison.Ordinal))
                .Select(entry => entry.Key)];
            foreach (string id in matches)
            {
                Remove(target, id);
            }

            return matches.Length;
        }

        internal void Restore(Entity target)
        {
            ITreeAttribute? effects = GetEffects(target);
            if (effects is null)
            {
                return;
            }

            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            foreach ((string id, ITreeAttribute entry) in Entries(effects).ToArray())
            {
                long expiry = entry.GetLong("expiresAt");
                if (expiry != 0 && expiry <= now)
                {
                    Remove(target, id);
                    continue;
                }

                ApplyToStats(target, id, entry.GetString("attribute"), entry.GetFloat("value"));
            }

            MarkDirty(target);
            RefreshPlayerStats(target);
        }

        internal static bool TryGetDetails(Entity entity, string modifierKey, out ActiveCharacterEffect? effect)
        {
            effect = null;
            if (!modifierKey.StartsWith(MODIFIER_PREFIX, StringComparison.Ordinal))
            {
                return false;
            }

            string id = modifierKey[MODIFIER_PREFIX.Length..];
            ITreeAttribute? entry = GetEffects(entity)?.GetTreeAttribute(id);
            if (entry is null)
            {
                return false;
            }

            long expiry = entry.GetLong("expiresAt");
            double? remaining = expiry == 0
                ? null
                : Math.Max(0d, (expiry - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 1000d);
            effect = new ActiveCharacterEffect(id, entry.GetString("attribute"), entry.GetString("source"),
                entry.GetString("category"), entry.GetFloat("value"), remaining);
            return true;
        }

        internal static IReadOnlyList<CharacterAttributeModifier> GetModifiers(Entity entity, string attribute)
        {
            ITreeAttribute? effects = GetEffects(entity);
            if (effects is null)
            {
                return [];
            }

            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            return [.. Entries(effects)
                .Where(entry => (entry.Value.GetLong("expiresAt") == 0 || entry.Value.GetLong("expiresAt") > now) &&
                    string.Equals(entry.Value.GetString("attribute"), attribute, StringComparison.Ordinal))
                .Select(entry => new CharacterAttributeModifier(attribute, entry.Value.GetString("source"),
                    entry.Value.GetFloat("value"), true, entry.Value.GetString("category"),
                    entry.Value.GetLong("expiresAt") == 0 ? null : (entry.Value.GetLong("expiresAt") - now) / 1000d, entry.Key))];
        }

        internal static IEnumerable<string> GetAttributeCodes(Entity entity)
        {
            ITreeAttribute? effects = GetEffects(entity);
            return effects is null
                ? []
                : Entries(effects).Select(entry => entry.Value.GetString("attribute"))
                    .Where(attribute => !string.IsNullOrWhiteSpace(attribute)).ToArray();
        }

        internal static string ModifierKey(string id) => MODIFIER_PREFIX + id;

        private static ITreeAttribute? GetEffects(Entity entity)
            => entity.WatchedAttributes.GetTreeAttribute(ROOT_KEY)?.GetTreeAttribute(STORAGE_KEY);

        private static ITreeAttribute GetOrCreateEffects(Entity entity)
        {
            ITreeAttribute root = entity.WatchedAttributes.GetOrAddTreeAttribute(ROOT_KEY);
            root.SetInt("version", 1);
            return root.GetOrAddTreeAttribute(STORAGE_KEY);
        }

        private static void MarkDirty(Entity entity) => entity.WatchedAttributes.MarkPathDirty(ROOT_KEY);

        private static void RefreshPlayerStats(Entity entity)
        {
            if (entity is EntityPlayer { Player: IServerPlayer player })
            {
                PlayerStatHandler.Refresh(player);
            }
        }

        private void EnsureServerEntity(Entity target)
        {
            if (_api.Side != EnumAppSide.Server || !ReferenceEquals(target.Api, _api))
            {
                throw new InvalidOperationException("Character effects can only be changed for entities on this server.");
            }
        }

        private static KeyValuePair<string, IAttribute>? FindMatch(ITreeAttribute effects, CharacterEffectDefinition effect)
        {
            foreach ((string key, ITreeAttribute value) in Entries(effects))
            {
                if (string.Equals(value.GetString("attribute"), effect.Attribute, StringComparison.Ordinal) &&
                    string.Equals(value.GetString("source"), effect.Source, StringComparison.Ordinal) &&
                    string.Equals(value.GetString("category"), effect.Category, StringComparison.Ordinal))
                {
                    return new KeyValuePair<string, IAttribute>(key, value);
                }
            }

            return null;
        }

        private static IEnumerable<(string Key, ITreeAttribute Value)> Entries(ITreeAttribute tree)
        {
            if (tree is not TreeAttribute concrete)
            {
                yield break;
            }

            foreach (KeyValuePair<string, IAttribute> entry in concrete)
            {
                if (entry.Value is ITreeAttribute child)
                {
                    yield return (entry.Key, child);
                }
            }
        }

        private static void ApplyToStats(Entity target, string id, string attribute, float value) => target.Stats.Set(attribute, ModifierKey(id), value, false);

        private static void Write(ITreeAttribute entry, CharacterEffectDefinition effect, long expiresAt)
        {
            entry.SetString("attribute", effect.Attribute);
            entry.SetString("source", effect.Source);
            entry.SetString("category", effect.Category);
            entry.SetFloat("value", effect.Value);
            entry.SetLong("expiresAt", expiresAt);
        }

        private static long Expiry(long now, CharacterEffectDefinition effect)
            => effect.DurationSeconds is double duration ? now + DurationMilliseconds(duration) : 0;

        private static long DurationMilliseconds(double seconds) => (long)Math.Clamp(Math.Ceiling(seconds * 1000d), 1d, long.MaxValue / 2d);
    }
}
