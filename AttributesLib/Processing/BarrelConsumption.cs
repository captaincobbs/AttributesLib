using System;
using System.Collections.Generic;

namespace AttributesLib.Processing
{
    internal static class BarrelConsumption
    {
        internal static int[] Calculate(IReadOnlyList<(int Quantity, int? ConsumeQuantity)> ingredients,
            int outputQuantity, int batchOutput)
        {
            if (outputQuantity <= 0 || batchOutput <= 0 || outputQuantity % batchOutput != 0)
            {
                return [];
            }

            int[] consumed = new int[ingredients.Count];
            bool retained = false;
            for (int index = 0; index < ingredients.Count; index++)
            {
                (int Quantity, int? ConsumeQuantity) ingredient = ingredients[index];
                if (ingredient.Quantity < 0 || ingredient.ConsumeQuantity is < 0)
                {
                    return [];
                }

                int quantity = ingredient.Quantity;
                if (!retained && ingredient.ConsumeQuantity is int amount && quantity > 0)
                {
                    long requested = (long)amount * (outputQuantity / batchOutput);
                    if (requested < quantity)
                    {
                        quantity = (int)requested;
                        retained = true;
                    }
                }

                consumed[index] = quantity;
            }

            return consumed;
        }
    }
}
