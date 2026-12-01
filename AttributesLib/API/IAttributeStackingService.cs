using AttributesLib.Stacking;

using Vintagestory.API.Common;

namespace AttributesLib.API
{
    public interface IAttributeStackingService
    {
        /// <summary>Plan only attribute changes; caller must enforce normal item and inventory compatibility.</summary>
        bool TryPlan(ItemStack destination, ItemStack source, int movedQuantity, out AttributeStackingPlan? plan);
    }
}
