using AttributesLib.API;
using AttributesLib.Behaviors;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal class BlockEntityAttributeStore : TreeAttributeStore
    {
        private BlockEntity blockEntity;
        protected override JsonObject? GetDefinitionAttributes() => blockEntity.Block?.Attributes;

        public BlockEntityAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, BlockEntityAttributeBehavior entityBehavior) : base(registry, serializers, entityBehavior.Attributes, Definitions.AttributeTarget.BlockEntity)
        {
            blockEntity = entityBehavior.Blockentity;
        }

        protected override void OnChanged(string code)
        {
            blockEntity.MarkDirty();
        }
    }
}