using System;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Stacking
{
    public sealed class AttributeStackingPlan
    {
        internal const string ROOT_KEY = "attributeslib";
        private readonly IAttribute? _result;
        private readonly IAttribute? _original;
        private readonly EnumItemClass _itemClass;
        private readonly int _itemId;

        internal AttributeStackingPlan(ItemStack destination, IAttribute? result)
        {
            _itemClass = destination.Class;
            _itemId = destination.Id;
            this._result = result?.Clone();
            _original = destination.Attributes[ROOT_KEY]?.Clone();
        }

        /// <summary>Apply the planned attribute payload after a successful inventory merge; does not change stack size.</summary>
        public void ApplyTo(ItemStack destination)
        {
            ArgumentNullException.ThrowIfNull(destination);
            if (destination.Class != _itemClass || destination.Id != _itemId)
            {
                throw new InvalidOperationException("Stack type changed after planning.");
            }

            if (!AttributeStackingService.SamePayload(destination.Attributes[ROOT_KEY], _original))
            {
                throw new InvalidOperationException("Stack attributes changed after planning.");
            }

            if (_result is null)
            {
                destination.Attributes.RemoveAttribute(ROOT_KEY);
            }
            else
            {
                destination.Attributes[ROOT_KEY] = _result.Clone();
            }
        }
    }
}

