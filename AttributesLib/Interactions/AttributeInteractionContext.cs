using System;

using AttributesLib.Requirements;

using Vintagestory.API.Common;

namespace AttributesLib.Interactions
{
    /// <summary>Live game objects supplied by a trusted mod on the game thread, never deserialized from a client packet.</summary>
    public sealed class AttributeInteractionContext
    {
        public AttributeRequirementContext Requirements { get; }
        public EntityAgent? Actor => Requirements.Actor;
        public ItemSlot? HeldItem { get; init; }
        public ItemSlot? TargetItem { get; init; }
        public BlockSelection? BlockSelection { get; init; }
        public EntitySelection? EntitySelection { get; init; }

        public AttributeInteractionContext(AttributeRequirementContext requirements)
        {
            Requirements = requirements ?? throw new ArgumentNullException(nameof(requirements));
        }
    }
}