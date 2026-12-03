using AttributesLib.Lifecycle;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class CraftingLifecycleTests
    {
        private static readonly int[] _expected = [3, 1];

        [Test]
        public void InputsUseRecipeQuantitiesNotWholeStacksAndExcludeTools()
        {
            Item grain = new() { ItemId = 100, Code = new AssetLocation("test", "grain") };
            Item salt = new() { ItemId = 101, Code = new AssetLocation("test", "salt") };
            Item tool = new() { ItemId = 102, Code = new AssetLocation("test", "tool") };
            GridRecipe recipe = new()
            {
                ResolvedIngredients =
                [
                    Ingredient(grain, 3),
                    Ingredient(salt, 1),
                    Ingredient(tool, 1, true)
                ]
            };

            ItemStack grainStack = new(grain, 20);
            ItemStack saltStack = new(salt, 50);
            ItemStack toolStack = new(tool, 1);
            ItemSlot[] slots = [new DummySlot(grainStack), new DummySlot(saltStack), new DummySlot(toolStack)];
            Assert.Multiple(() =>
            {
                Assert.That(TransferHooks.TryGetCraftingInputs(recipe, slots, out List<(ItemStack Stack, int Quantity)>? inputs), Is.True);
                Assert.That(inputs.Select(input => input.Quantity), Is.EqualTo(_expected));
                Assert.That(inputs.Select(input => input.Stack), Is.EqualTo(new[] { grainStack, saltStack }));
            });
        }

        [Test]
        public void AmbiguousOrPooledIngredientsDoNotGuessWeights()
        {
            Item grain = new() { ItemId = 100, Code = new AssetLocation("test", "grain") };
            GridRecipe recipe = new() { ResolvedIngredients = [Ingredient(grain, 1), Ingredient(grain, 3)] };
            DummySlot slot = new(new ItemStack(grain, 10));
            Assert.Multiple(() =>
            {
                Assert.That(TransferHooks.TryGetCraftingInputs(recipe, [slot], out _), Is.False);
                Assert.That(TransferHooks.TryGetCraftingInputs(recipe, [slot, new DummySlot(new ItemStack(grain, 10))], out _), Is.False);
            });
        }

        private static CraftingRecipeIngredient Ingredient(Item item, int quantity, bool tool = false)
        {
            return new CraftingRecipeIngredient
            {
                Code = item.Code,
                MatchingType = EnumRecipeMatchType.Wildcard,
                Type = EnumItemClass.Item,
                StackSize = quantity,
                ResolvedItemStack = new ItemStack(item, quantity),
                IsTool = tool,
                Consume = !tool,
                ToolDurabilityCost = 0
            };
        }
    }

}
