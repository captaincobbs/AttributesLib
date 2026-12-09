using AttributesLib.Definitions;
using AttributesLib.Extensions;
using AttributesLib.Registry;
using AttributesLib.Serialization;
using AttributesLib.Storage;
using AttributesLib.Transfers;
using AttributesLib.Transfers.Handlers;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class JsonAttributeAssignmentTests
    {
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;
        private AttributeDefinition<float> _quality = null!;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _serializers = new();
            BuiltInSerializers.Register(_serializers);
            _quality = new("test:quality", 1f, AttributeTarget.ItemStack,
                AttributeTransferPolicy.WeightedAverage, value => float.IsFinite(value) && value >= 0 && value <= 3);
            _registry.Register(_quality);
        }

        private static ItemStack Stack(string json)
        {
            Item item = new() { Attributes = new JsonObject(JObject.Parse(json)) };
            return new ItemStack(item);
        }

        [Test]
        public void InheritedValueDoesNotAllocateSavedData()
        {
            ItemStack stack = Stack("""{"attributeslib":{"test:quality":1.25}}""");
            ItemStackAttributeStore store = new(_registry, _serializers, stack);
            Assert.Multiple(() =>
            {
                Assert.That(store.TryGet(_quality, out float value), Is.True);
                Assert.That(value, Is.EqualTo(1.25f));
                Assert.That(store.TryGetInherited(_quality, out _), Is.True);
                Assert.That(store.TryGetStored(_quality, out _), Is.False);
                Assert.That(store.Contains(_quality.Code), Is.False);
                Assert.That(stack.Attributes.HasAttribute("attributeslib"), Is.False);
            });
        }

        [Test]
        public void InstanceOverridesInheritedValueAndRemovalRevealsIt()
        {
            ItemStack stack = Stack("""{"attributeslib":{"test:quality":1.25}}""");
            ItemStackAttributeStore store = new(_registry, _serializers, stack);
            store.Set(_quality, 2f);
            Assert.Multiple(() =>
            {
                Assert.That(store.Get(_quality), Is.EqualTo(2f));
                Assert.That(store.TryGetStored(_quality, out float stored), Is.True);
                Assert.That(stored, Is.EqualTo(2f));
                Assert.That(store.TryGetInherited(_quality, out float inherited), Is.True);
                Assert.That(inherited, Is.EqualTo(1.25f));
                Assert.That(store.Remove(_quality.Code), Is.True);
            });
            Assert.Multiple(() =>
            {
                Assert.That(store.Get(_quality), Is.EqualTo(1.25f));
                Assert.That(stack.Attributes.HasAttribute("attributeslib"), Is.False);
            });
        }

        [TestCase("{\"attributeslib\":{\"test:quality\":\"2\"}}")]
        [TestCase("{\"attributeslib\":{\"test:quality\":4}}")]
        [TestCase("{\"attributeslib\":{\"test:quality\":null}}")]
        [TestCase("{\"attributeslib\":2}")]
        [TestCase("{}")]
        public void InvalidOrMissingAssignmentFallsBack(string json)
        {
            ItemStackAttributeStore store = new(_registry, _serializers, Stack(json));
            Assert.Multiple(() =>
            {
                Assert.That(store.TryGet(_quality, out float value), Is.False);
                Assert.That(value, Is.EqualTo(1f));
            });
        }

        [Test]
        public void InvalidSavedValueIsPreservedAndInheritedValueUsed()
        {
            ItemStack stack = Stack("""{"attributeslib":{"test:quality":1.25}}""");
            ItemStackAttributeStore store = new(_registry, _serializers, stack);
            store.Set(_quality, 2f);
            ITreeAttribute values = stack.Attributes.GetTreeAttribute("attributeslib").GetTreeAttribute("values");
            values[_quality.Code] = new StringAttribute("old-format");
            Assert.Multiple(() =>
            {
                Assert.That(store.Get(_quality), Is.EqualTo(1.25f));
                Assert.That(store.TryGetStored(_quality, out _), Is.False);
                Assert.That(values[_quality.Code], Is.TypeOf<StringAttribute>());
            });
        }

        [Test]
        public void ModifiersUseInheritedBase()
        {
            ItemStackAttributeStore store = new(_registry, _serializers, Stack("""{"attributeslib":{"test:quality":1.25}}"""));
            store.SetModifier(_quality, new("test:bonus", AttributeOperation.Multiply, 2f));
            Assert.That(store.GetEffective(_quality), Is.EqualTo(2.5f));
        }

        [Test]
        public void TransfersIncludeInheritedValues()
        {
            AttributeTransferHandlerRegistry handlers = new();
            BuiltInTransferHandlers.Register(handlers);
            AttributeTransferService transfers = new(_registry, handlers);
            ItemStackAttributeStore first = new(_registry, _serializers, Stack("""{"attributeslib":{"test:quality":1.5}}"""));
            ItemStackAttributeStore second = new(_registry, _serializers, Stack("{}"));
            ItemStackAttributeStore output = new(_registry, _serializers, Stack("{}"));
            Assert.Multiple(() =>
            {
                Assert.That(transfers.Transfer(_quality, new([new(first, 2), new(second, 2)], output)), Is.True);
                Assert.That(output.Get(_quality), Is.EqualTo(1.25f));
                Assert.That(output.TryGetStored(_quality, out _), Is.True);
            });
        }

        [Test]
        public void SlotsFollowCurrentStack()
        {
            DummySlot slot = new(Stack("""{"attributeslib":{"test:quality":1.25}}"""));
            ItemSlotAttributeStore store = new(_registry, _serializers, slot);
            Assert.That(store.Get(_quality), Is.EqualTo(1.25f));
            slot.Itemstack = Stack("""{"attributeslib":{"test:quality":2}}""");
            Assert.That(store.Get(_quality), Is.EqualTo(2f));
            slot.Itemstack = null;
            Assert.That(store.Get(_quality), Is.EqualTo(1f));
        }
    }
}
