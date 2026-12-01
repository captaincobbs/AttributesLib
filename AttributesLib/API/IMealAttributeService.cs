using System.Collections.Generic;

using AttributesLib.Definitions;

using Vintagestory.API.Common;

namespace AttributesLib.API
{
    public interface IMealAttributeService
    {
        bool TryGetAggregate<T>(IEnumerable<ItemStack> ingredients, AttributeDefinition<T> definition,
            out T value, AttributeTransferPolicy policy = AttributeTransferPolicy.WeightedAverage, System.Func<ItemStack, double>? weight = null);
        bool TryGetAggregate<T>(IWorldAccessor world, ItemStack meal, AttributeDefinition<T> definition,
            out T value, AttributeTransferPolicy policy = AttributeTransferPolicy.WeightedAverage, System.Func<ItemStack, double>? weight = null);
        bool TryGetAggregate<T>(BlockEntity meal, AttributeDefinition<T> definition,
            out T value, AttributeTransferPolicy policy = AttributeTransferPolicy.WeightedAverage, System.Func<ItemStack, double>? weight = null);
    }
}