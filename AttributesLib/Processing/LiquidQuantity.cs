using System;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AttributesLib.Processing
{
    public static class LiquidQuantity
    {
        public static double ToLitres(int portions, double itemsPerLitre)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(portions);

            if (!double.IsFinite(itemsPerLitre) || itemsPerLitre <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(itemsPerLitre));
            }

            double litres = portions / itemsPerLitre;
            if (!double.IsFinite(litres))
            {
                throw new ArgumentOutOfRangeException(nameof(itemsPerLitre));
            }

            return litres;
        }

        public static bool TryGetLitres(ItemStack stack, out double litres)
        {
            litres = 0;
            if (stack?.Collectible is null || stack.StackSize < 0)
            {
                return false;
            }

            WaterTightContainableProps? properties = BlockLiquidContainerBase.GetContainableProps(stack);
            if (properties?.Containable != true || !float.IsFinite(properties.ItemsPerLitre) || properties.ItemsPerLitre <= 0)
            {
                return false;
            }

            litres = ToLitres(stack.StackSize, properties.ItemsPerLitre);
            return true;
        }
    }
}
