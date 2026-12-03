using System;

using AttributesLib.API;
using AttributesLib.Definitions;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal sealed class ItemSlotAttributeStore : TreeAttributeStore
    {
        private readonly ItemSlot _slot;
        protected override JsonObject? GetDefinitionAttributes() => _slot.Itemstack?.Collectible?.Attributes;
        public ItemSlotAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, ItemSlot slot)
        : base(registry, serializers, () => slot.Itemstack?.Attributes, () => slot.Itemstack?.Attributes ?? throw new InvalidOperationException("The inventory slot is empty."), AttributeTarget.ItemStack)
        {
            this._slot = slot;
        }

        protected override void OnChanged(string code) => _slot.MarkDirty();
    }
}