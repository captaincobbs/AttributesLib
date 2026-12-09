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
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;
        private MealAttributeService _meals = null!;
        private AttributeStackingService _stacking = null!;
        private AttributeDefinition<float> _quality = null!;

        [SetUp]
        public void SetUp()
        {
            _registry = new();
            _serializers = new();
            BuiltInSerializers.Register(_serializers);
            AttributeTransferHandlerRegistry handlers = new();
            BuiltInTransferHandlers.Register(handlers);
            _meals = new(new AttributeTransferService(_registry, handlers), Store);
            _stacking = new(_registry, _serializers);
            _quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, stackingPolicy: AttributeStackingPolicy.WeightedAverage);
            _registry.Register(_quality);
        }

        private ItemStackAttributeStore Store(ItemStack stack) => new(_registry, _serializers, stack);
        private static ItemStack Stack(int id, int quantity) => new(new Item { ItemId = id }, quantity);

        [Test]
        public void MealAggregateUsesPerServingQuantitiesAndDoesNotMutateIngredients()
        {
            ItemStack first = Stack(1, 3);
            ItemStack second = Stack(2, 1);
            Store(second).Set(_quality, 1.4f);
            Assert.Multiple(() =>
            {
                Assert.That(_meals.TryGetAggregate([first, second], _quality, out float value), Is.True);
                Assert.That(value, Is.EqualTo(1.1f).Within(0.00001f));
                Assert.That(first.Attributes.HasAttribute("attributeslib"), Is.False);
                Assert.That(Store(second).Get(_quality), Is.EqualTo(1.4f));
            });
        }

        [Test]
        public void CustomMealWeightsCanNormalizeNativeLiquidPortions()
        {
            ItemStack first = Stack(1, 1);
            ItemStack second = Stack(2, 100);
            Store(second).Set(_quality, 1.4f);
            Assert.Multiple(() =>
            {
                Assert.That(_meals.TryGetAggregate([first, second], _quality, out float value, weight: ingredient => ingredient.Id == 2 ? LiquidQuantity.ToLitres(ingredient.StackSize, 100) : ingredient.StackSize), Is.True);
                Assert.That(value, Is.EqualTo(1.2f).Within(0.00001f));
                Assert.That(_meals.TryGetAggregate([first, second], _quality, out _, weight: _ => double.NaN), Is.False);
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
                Assert.That(_meals.TryGetAggregate([], _quality, out float value), Is.False);
                Assert.That(value, Is.EqualTo(1f));
            });
        }

        [Test]
        public void DifferentMealProfilesStaySeparate()
        {
            ItemStack first = Stack(1, 2);
            ItemStack second = Stack(1, 2);
            Assert.That(LiquidMealHooks.SameMetadata(first, second), Is.True);
            Store(second).Set(_quality, 1.4f);
            Assert.That(LiquidMealHooks.SameMetadata(first, second), Is.False);
        }

        [Test]
        public void LiquidPortionsUseActualMovedAmount()
        {
            ItemStack destination = Stack(1, 100);
            ItemStack source = Stack(1, 100);
            Store(source).Set(_quality, 1.6f);
            Assert.That(_stacking.TryPlan(destination, source, 50, out AttributeStackingPlan? plan), Is.True);
            plan!.ApplyTo(destination);
            Assert.Multiple(() =>
            {
                Assert.That(Store(destination).Get(_quality), Is.EqualTo(1.2f).Within(0.00001f));
                Assert.That(source.StackSize, Is.EqualTo(100));
                Assert.That(Store(source).Get(_quality), Is.EqualTo(1.6f));
            });
        }
    }

}
