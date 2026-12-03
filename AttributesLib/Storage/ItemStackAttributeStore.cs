using AttributesLib.API;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal sealed class ItemStackAttributeStore : TreeAttributeStore
    {
        private readonly ItemStack _stack;
        protected override JsonObject? GetDefinitionAttributes() => _stack.Collectible?.Attributes;
        public ItemStackAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, ItemStack stack) : base(registry, serializers, stack.Attributes, Definitions.AttributeTarget.ItemStack)
        {
            this._stack = stack;
        }
    }
}