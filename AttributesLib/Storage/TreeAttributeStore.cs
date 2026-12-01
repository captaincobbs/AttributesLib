using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Exceptions;
using AttributesLib.Modifiers;
using AttributesLib.Serialization;

using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace AttributesLib.Storage
{
    internal class TreeAttributeStore : AttributeStore, IAttributeModifierStore
    {
        private const string RootKey = "attributeslib";
        private const string ValuesKey = "values";
        private const string ModifiersKey = "modifiers";
        private const string VersionKey = "version";
        private const int CurrentVersion = 1;

        private readonly Func<ITreeAttribute?> readRoot;
        private readonly Func<ITreeAttribute> createRoot;

        private readonly IAttributeSerializerRegistry serializers;

        public override AttributeTarget Target { get; }

        protected TreeAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, ITreeAttribute root, AttributeTarget target) : this(registry, serializers, () => root, () => root, target)
        {

        }

        protected TreeAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, Func<ITreeAttribute?> readRoot, Func<ITreeAttribute> createRoot, AttributeTarget target) : base(registry)
        {
            this.readRoot = readRoot;
            this.createRoot = createRoot;
            this.serializers = serializers;
            Target = target;
        }

        protected override bool TryRead<T>(string code, out T value)
        {
            ITreeAttribute? values = GetSection(ValuesKey);
            if (values?[code] is not IAttribute attribute)
            {
                value = default!;
                return false;
            }

            IAttributeSerializer<T> serializer = serializers.Get<T>();
            try
            {
                value = serializer.Deserialize(attribute);
                return true;
            }
            catch (AttributeFormatException)
            {
                // Preserve the original data so a later migration might fix it
                value = default!;
                return false;
            }
        }

        protected override void Write<T>(string code, T value)
        {
            IAttributeSerializer<T> serializer = serializers.Get<T>();
            IAttribute serialized = serializer.Serialize(value);
            NativeAttributePayload.Validate(serialized);
            ITreeAttribute values = GetOrCreateSection(ValuesKey);
            values[code] = serialized;
        }

        public override bool Contains(string code)
        {
            return GetSection(ValuesKey)?.HasAttribute(code) ?? false;
        }

        public override bool Remove(string code)
        {
            ITreeAttribute? values = GetSection(ValuesKey);
            if (values is null || !values.HasAttribute(code))
            {
                return false;
            }

            values.RemoveAttribute(code);
            CleanupStorage();
            OnChanged(code);
            return true;
        }

        private static ITreeAttribute? ReadTree(ITreeAttribute parent, string key)
        {
            if (!parent.HasAttribute(key))
            {
                return null;
            }

            return parent[key] as ITreeAttribute ?? throw new InvalidOperationException($"Invalid attribute storage tree: {key}.");
        }

        private ITreeAttribute? GetSection(string sectionKey)
        {
            ITreeAttribute? root = readRoot();
            if (root is null)
            {
                return null;
            }

            ITreeAttribute? storage = ReadTree(root, RootKey);
            if (storage is null)
            {
                return null;
            }

            if (storage.GetInt(VersionKey) != CurrentVersion)
            {
                throw new InvalidOperationException("Unsupported attribute storage version");
            }

            return ReadTree(storage, sectionKey);
        }

        private ITreeAttribute GetOrCreateSection(string sectionKey)
        {
            ITreeAttribute root = createRoot();
            ITreeAttribute? storage = ReadTree(root, RootKey);
            if (storage is null)
            {
                storage = new TreeAttribute();
                storage.SetInt(VersionKey, CurrentVersion);

                root[RootKey] = storage;
            }

            if (storage.GetInt(VersionKey) != CurrentVersion)
            {
                throw new InvalidOperationException("Unsupported attribute storage version.");
            }

            ITreeAttribute? values = ReadTree(storage, sectionKey);
            if (values is null)
            {
                values = new TreeAttribute();
                storage[sectionKey] = values;
            }

            return values;
        }

        private static string GetPositionKey(BlockPos position)
        {
            return $"{position.dimension}:{position.X}:{position.Y}:{position.Z}";
        }

        public void SetModifier<T>(AttributeDefinition<T> definition, AttributeModifier<T> modifier)
        {
            ValidateDefinition(definition);

            ArgumentNullException.ThrowIfNull(modifier, nameof(modifier));
            ArgumentException.ThrowIfNullOrWhiteSpace(modifier.Source, nameof(modifier.Source));

            if (!IsValidOperand(modifier.Value) || !Enum.IsDefined(modifier.Operation))
            {
                throw new ArgumentOutOfRangeException(nameof(modifier.Operation));
            }

            IAttributeSerializer<T> serializer = serializers.Get<T>();
            TreeAttribute entry = new();

            entry.SetString("operation", modifier.Operation.ToString());
            entry.SetInt("priority", modifier.Priority);
            IAttribute serialized = serializer.Serialize(modifier.Value);
            NativeAttributePayload.Validate(serialized);
            entry["value"] = serialized;
            ITreeAttribute modifiers = GetOrCreateSection(ModifiersKey);
            ITreeAttribute attributeModifiers = modifiers.GetOrAddTreeAttribute(definition.Code);
            attributeModifiers[modifier.Source] = entry;

            OnChanged(definition.Code);
        }

        public IReadOnlyCollection<AttributeModifier<T>> GetModifiers<T>(AttributeDefinition<T> definition)
        {
            ValidateDefinition(definition);
            ITreeAttribute? modifiers = GetSection(ModifiersKey);
            ITreeAttribute? attributeModifiers = modifiers?.GetTreeAttribute(definition.Code);

            if (attributeModifiers is null)
            {
                return [];
            }

            IAttributeSerializer<T> serializer = serializers.Get<T>();
            List<AttributeModifier<T>> result = [];
            foreach (KeyValuePair<string, IAttribute> pair in attributeModifiers)
            {
                if (pair.Value is not ITreeAttribute entry)
                {
                    continue;
                }

                if (!Enum.TryParse(entry.GetString("operation"), out AttributeOperation operation) || !Enum.IsDefined(operation))
                {
                    continue;
                }

                if (entry["value"] is not IAttribute serialized)
                {
                    continue;
                }

                try
                {
                    T value = serializer.Deserialize(serialized);
                    if (IsValidOperand(value))
                    {
                        result.Add(new AttributeModifier<T>(pair.Key, operation, value, entry.GetInt("priority")));
                    }
                }
                catch (AttributeFormatException)
                {
                    // Preserve invalid serialized data for future migration
                }
            }

            return result;
        }

        public bool RemoveModifier<T>(AttributeDefinition<T> definition, string source)
        {
            ValidateDefinition(definition);
            ITreeAttribute? modifiers = GetSection(ModifiersKey);
            ITreeAttribute? attributeModifiers = modifiers?.GetTreeAttribute(definition.Code);

            if (attributeModifiers is null || !attributeModifiers.HasAttribute(source))
            {
                return false;
            }

            attributeModifiers.RemoveAttribute(source);
            if (attributeModifiers.Count == 0)
            {
                modifiers!.RemoveAttribute(definition.Code);
            }

            CleanupStorage();
            OnChanged(definition.Code);

            return true;
        }

        private static bool IsValidOperand<T>(T value)
        {
            return value switch
            {
                null => false,
                float number => float.IsFinite(number),
                double number => double.IsFinite(number),
                _ => true
            };
        }

        private void CleanupStorage()
        {
            ITreeAttribute? root = readRoot();
            ITreeAttribute? storage = root?.GetTreeAttribute(RootKey);

            if (storage is null)
            {
                return;
            }

            if (storage.GetTreeAttribute(ValuesKey) is { Count: 0 })
            {
                storage.RemoveAttribute(ValuesKey);
            }

            if (storage.GetTreeAttribute(ModifiersKey) is { Count: 0 })
            {
                storage.RemoveAttribute(ModifiersKey);
            }

            if (storage.Count == 1 && storage.HasAttribute(VersionKey))
            {
                root!.RemoveAttribute(RootKey);
            }
        }
    }
}