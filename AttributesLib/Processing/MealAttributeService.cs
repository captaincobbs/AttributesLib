using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Transfers;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AttributesLib.Processing
{
    internal sealed class MealAttributeService : IMealAttributeService
    {
        private readonly IAttributeTransferService _transfers;
        private readonly System.Func<ItemStack, IAttributeStore> _getStore;

        internal MealAttributeService(IAttributeTransferService transfers, System.Func<ItemStack, IAttributeStore> getStore)
        {
            this._transfers = transfers;
            this._getStore = getStore;
        }

        public bool TryGetAggregate<T>(IEnumerable<ItemStack> ingredients, AttributeDefinition<T> definition,
            out T value, AttributeTransferPolicy policy = AttributeTransferPolicy.WeightedAverage, System.Func<ItemStack, double>? weight = null)
        {
            ArgumentNullException.ThrowIfNull(ingredients);
            ArgumentNullException.ThrowIfNull(definition);
            value = definition.DefaultValue;
            if ((definition.Targets & AttributeTarget.ItemStack) == 0 || policy == AttributeTransferPolicy.Custom)
            {
                return false;
            }

            List<AttributeTransferInput> inputs = [];
            foreach (ItemStack ingredient in ingredients)
            {
                if (ingredient is not null && ingredient.StackSize > 0)
                {
                    // Clone snapshots: read-only aggregation must not mutate meal contents.
                    double ingredientWeight = weight?.Invoke(ingredient.Clone()) ?? ingredient.StackSize;
                    if (!double.IsFinite(ingredientWeight) || ingredientWeight <= 0)
                    {
                        return false;
                    }

                    inputs.Add(new(_getStore(ingredient.Clone()), ingredientWeight));
                }
            }

            if (inputs.Count == 0)
            {
                return false;
            }

            IAttributeStore destination = _getStore(new ItemStack { Attributes = new Vintagestory.API.Datastructures.TreeAttribute() });
            if (!_transfers.Transfer(new AttributeTransferMapping<T>(definition, definition, policy),
                new AttributeTransferContext(inputs, destination, AttributeTransferKind.Generic)))
            {
                return false;
            }

            value = destination.Get(definition);
            return true;
        }

        public bool TryGetAggregate<T>(IWorldAccessor world, ItemStack meal, AttributeDefinition<T> definition, out T value, AttributeTransferPolicy policy = AttributeTransferPolicy.WeightedAverage, System.Func<ItemStack, double>? weight = null)
        {
            value = definition.DefaultValue;
            return meal?.Collectible is IBlockMealContainer container && container.GetQuantityServings(world, meal) > 0 && TryGetAggregate(container.GetNonEmptyContents(world, meal) ?? [], definition, out value, policy, weight);
        }

        public bool TryGetAggregate<T>(BlockEntity meal, AttributeDefinition<T> definition, out T value, AttributeTransferPolicy policy = AttributeTransferPolicy.WeightedAverage, System.Func<ItemStack, double>? weight = null)
        {
            value = definition.DefaultValue;
            return meal is IBlockEntityMealContainer container && container.QuantityServings > 0 && TryGetAggregate(container.GetNonEmptyContentStacks(false) ?? [], definition, out value, policy, weight);
        }
    }
}


