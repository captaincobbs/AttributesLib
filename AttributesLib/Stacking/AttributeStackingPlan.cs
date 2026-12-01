using System;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Stacking
{
    public sealed class AttributeStackingPlan
    {
        internal const string RootKey = "attributeslib";
        private readonly IAttribute? result;
        private readonly IAttribute? original;
        private readonly EnumItemClass itemClass;
        private readonly int itemId;

        internal AttributeStackingPlan(ItemStack destination, IAttribute? result)
        {
            itemClass = destination.Class;
            itemId = destination.Id;
            this.result = result?.Clone();
            original = destination.Attributes[RootKey]?.Clone();
        }

        /// <summary>Apply the planned attribute payload after a successful inventory merge; does not change stack size.</summary>
        public void ApplyTo(ItemStack destination)
        {
            ArgumentNullException.ThrowIfNull(destination);
            if (destination.Class != itemClass || destination.Id != itemId)
            {
                throw new InvalidOperationException("Stack type changed after planning.");
            }

            if (!AttributeStackingService.SamePayload(destination.Attributes[RootKey], original))
            {
                throw new InvalidOperationException("Stack attributes changed after planning.");
            }

            if (result is null)
            {
                destination.Attributes.RemoveAttribute(RootKey);
            }
            else
            {
                destination.Attributes[RootKey] = result.Clone();
            }
        }
    }
}

