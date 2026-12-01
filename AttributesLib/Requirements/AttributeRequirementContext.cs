using System;
using System.Collections.Generic;

using AttributesLib.API;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace AttributesLib.Requirements
{
    public sealed class AttributeRequirementContext
    {
        public EntityAgent? Actor { get; }
        public ItemSlot? HeldItem { get; init; }
        public ItemSlot? TargetItem { get; init; }
        public Block? Block { get; init; }
        public Entity? TargetEntity { get; init; }

        internal ItemSlot? GetItemSlot(string target)
        {
            IPlayerInventoryManager? inventory = (Actor as EntityPlayer)?.Player?.InventoryManager;
            return target switch
            {
                "heldItem" => HeldItem,
                "targetItem" => TargetItem,
                "activeItem" => inventory?.ActiveHotbarSlot,
                "offhand" => inventory?.OffhandHotbarSlot,
                "armorHead" => GetArmorSlot(inventory, EnumCharacterDressType.ArmorHead),
                "armorBody" => GetArmorSlot(inventory, EnumCharacterDressType.ArmorBody),
                "armorLegs" => GetArmorSlot(inventory, EnumCharacterDressType.ArmorLegs),
                _ => null
            };
        }

        private static ItemSlot? GetArmorSlot(IPlayerInventoryManager? inventory, EnumCharacterDressType dressType)
        {
            int slotIndex = (int)dressType;
            IInventory? equipment = inventory?.GetOwnInventory("character");
            return equipment is not null && slotIndex < equipment.Count ? equipment[slotIndex] : null;
        }

        internal Entity? GetEntity(string target)
        {
            return target switch
            {
                "actor" => Actor,
                "targetEntity" => TargetEntity,
                _ => null
            };
        }

        public AttributeRequirementContext(EntityAgent? actor = null)
        {
            Actor = actor;
        }

        private readonly Dictionary<string, IAttributeStore> stores = new(StringComparer.Ordinal);
        private readonly Dictionary<string, ICharacterAttributeStore> characters = new(StringComparer.Ordinal);

        public AttributeRequirementContext AddStore(string target, IAttributeStore store)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(target);
            ArgumentNullException.ThrowIfNull(store);
            stores.Add(target, store);
            return this;
        }

        public AttributeRequirementContext AddCharacter(string target, ICharacterAttributeStore store)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(target);
            ArgumentNullException.ThrowIfNull(store);
            characters.Add(target, store);
            return this;
        }

        public bool TryGetStore(string target, out IAttributeStore? store) => stores.TryGetValue(target, out store);
        public bool TryGetCharacter(string target, out ICharacterAttributeStore? store) => characters.TryGetValue(target, out store);
    }
}