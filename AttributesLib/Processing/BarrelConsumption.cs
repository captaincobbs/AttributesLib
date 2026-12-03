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
                (int quantity, int? consumeQuantity) = ingredients[index];
                if (quantity < 0 || consumeQuantity is < 0)
                {
                    return [];
                }

                if (!retained && consumeQuantity is int amount && quantity > 0)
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
