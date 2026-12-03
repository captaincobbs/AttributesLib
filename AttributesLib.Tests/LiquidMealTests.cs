using AttributesLib.Definitions;
using AttributesLib.Lifecycle;
using AttributesLib.Processing;
using AttributesLib.Registry;
using AttributesLib.Serialization;
using AttributesLib.Stacking;
using AttributesLib.Storage;
using AttributesLib.Transfers;
using AttributesLib.Transfers.Handlers;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class LiquidMealTests
    {
        private AttributeRegistry registry = null!;
        private AttributeSerializerRegistry serializers = null!;
        private MealAttributeService meals = null!;
        private AttributeStackingService stacking = null!;
        private AttributeDefinition<float> quality = null!;

        [SetUp]
        public void SetUp()
        {
            registry = new();
            serializers = new();
            BuiltInSerializers.Register(serializers);
            AttributeTransferHandlerRegistry handlers = new();
            BuiltInTransferHandlers.Register(handlers);
            meals = new(new AttributeTransferService(registry, handlers), Store);
            stacking = new(registry, serializers);
            quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, stackingPolicy: AttributeStackingPolicy.WeightedAverage);
            registry.Register(quality);
        }

        private ItemStackAttributeStore Store(ItemStack stack) => new(registry, serializers, stack);
        private static ItemStack Stack(int id, int quantity) => new(new Item { ItemId = id }, quantity);

        [Test]
        public void MealAggregateUsesPerServingQuantitiesAndDoesNotMutateIngredients()
        {
            ItemStack first = Stack(1, 3);
            ItemStack second = Stack(2, 1);
            Store(second).Set(quality, 1.4f);
            Assert.Multiple(() =>
            {
                Assert.That(meals.TryGetAggregate([first, second], quality, out float value), Is.True);
                Assert.That(value, Is.EqualTo(1.1f).Within(0.00001f));
                Assert.That(first.Attributes.HasAttribute("attributeslib"), Is.False);
                Assert.That(Store(second).Get(quality), Is.EqualTo(1.4f));
            });
        }

        [Test]
        public void CustomMealWeightsCanNormalizeNativeLiquidPortions()
        {
            ItemStack first = Stack(1, 1);
            ItemStack second = Stack(2, 100);
            Store(second).Set(quality, 1.4f);
            Assert.Multiple(() =>
            {
                Assert.That(meals.TryGetAggregate([first, second], quality, out float value, weight: ingredient => ingredient.Id == 2 ? LiquidQuantity.ToLitres(ingredient.StackSize, 100) : ingredient.StackSize), Is.True);
                Assert.That(value, Is.EqualTo(1.2f).Within(0.00001f));
                Assert.That(meals.TryGetAggregate([first, second], quality, out _, weight: _ => double.NaN), Is.False);
            });
        }

        [Test]
        public void PortionVolumeUsesPerLiquidConversionRate()
        {
            Assert.Multiple(() =>
            {
                Assert.That(LiquidQuantity.ToLitres(50, 100), Is.EqualTo(0.5));
                Assert.That(LiquidQuantity.ToLitres(50, 200), Is.EqualTo(0.25));
            });
            Assert.Throws<ArgumentOutOfRangeException>(() => LiquidQuantity.ToLitres(1, 0));
        }

        [Test]
        public void EmptyMealReturnsRegisteredDefault()
        {
            Assert.Multiple(() =>
            {
                Assert.That(meals.TryGetAggregate([], quality, out float value), Is.False);
                Assert.That(value, Is.EqualTo(1f));
            });
        }

        [Test]
        public void DifferentMealProfilesStaySeparate()
        {
            ItemStack first = Stack(1, 2);
            ItemStack second = Stack(1, 2);
            Assert.That(LiquidMealHooks.SameMetadata(first, second), Is.True);
            Store(second).Set(quality, 1.4f);
            Assert.That(LiquidMealHooks.SameMetadata(first, second), Is.False);
        }

        [Test]
        public void LiquidPortionsUseActualMovedAmount()
        {
            ItemStack destination = Stack(1, 100);
            ItemStack source = Stack(1, 100);
            Store(source).Set(quality, 1.6f);
            Assert.That(stacking.TryPlan(destination, source, 50, out AttributeStackingPlan? plan), Is.True);
            plan!.ApplyTo(destination);
            Assert.Multiple(() =>
            {
                Assert.That(Store(destination).Get(quality), Is.EqualTo(1.2f).Within(0.00001f));
                Assert.That(source.StackSize, Is.EqualTo(100));
                Assert.That(Store(source).Get(quality), Is.EqualTo(1.6f));
            });
        }
    }

}
