using System;

using AttributesLib.API;
using AttributesLib.Definitions;

using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal sealed class EntityAttributeStore : TreeAttributeStore
    {
        private readonly Entity _entity;
        protected override JsonObject? GetDefinitionAttributes() => _entity.Properties?.Attributes;
        private readonly AttributeSynchronization _synchronization;

        public EntityAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, Entity entity, AttributeSynchronization synchronization) : base(registry, serializers, () => GetTree(entity, synchronization), () => GetTree(entity, synchronization), AttributeTarget.Entity)
        {
            this._entity = entity;
            this._synchronization = synchronization;
        }

        private static ITreeAttribute GetTree(Entity entity, AttributeSynchronization synchronization)
        {
            return synchronization switch
            {
                AttributeSynchronization.Private => entity.Attributes,
                AttributeSynchronization.Synchronized => entity.WatchedAttributes,
                _ => throw new ArgumentOutOfRangeException(nameof(synchronization))
            };
        }

        protected override void OnChanged(string code)
        {
            if (_synchronization == AttributeSynchronization.Synchronized)
            {
                _entity.WatchedAttributes.MarkPathDirty("attributeslib");
            }
        }
    }
}