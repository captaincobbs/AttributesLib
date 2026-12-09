using AttributesLib.Definitions;
using AttributesLib.Registry;
using AttributesLib.Serialization;
using AttributesLib.Storage;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class AttributePersistenceTests
    {
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;
        private AttributeDefinition<float> _quality = null!;
        private ItemStack _stack = null!;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _serializers = new();
            BuiltInSerializers.Register(_serializers);
            _quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, value => float.IsFinite(value) && value >= 0);
            _registry.Register(_quality);
            _stack = new ItemStack
            {
                Attributes = new TreeAttribute()
            };
        }

        private ItemStackAttributeStore Store() => new(_registry, _serializers, _stack);

        [Test]
        public void MissingAttributeReturnsDefaultWithoutAllocating()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Store().TryGet(_quality, out float value), Is.False);
                Assert.That(value, Is.EqualTo(1f));
                Assert.That(_stack.Attributes.HasAttribute("attributeslib"), Is.False);
            });
        }

        [Test]
        public void ValuesSurviveReopeningAndBinaryRoundTrip()
        {
            Store().Set(_quality, 1.25f);
            Assert.That(Store().Get(_quality), Is.EqualTo(1.25f));
            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);
            _stack.Attributes.ToBytes(writer);
            stream.Position = 0;
            using BinaryReader reader = new(stream);
            TreeAttribute restored = new();
            restored.FromBytes(reader);
            _stack.Attributes = restored;
            Assert.That(Store().Get(_quality), Is.EqualTo(1.25f));
        }

        [Test]
        public void WrongStoredTypeFallsBackWithoutDestroyingData()
        {
            Store().Set(_quality, 1.25f);
            ITreeAttribute values = _stack.Attributes.GetTreeAttribute("attributeslib").GetTreeAttribute("values");
            values[_quality.Code] = new StringAttribute("old-format");
            Assert.Multiple(() =>
            {
                Assert.That(Store().TryGet(_quality, out float value), Is.False);
                Assert.That(value, Is.EqualTo(1f));
                Assert.That(values[_quality.Code], Is.TypeOf<StringAttribute>());
            });
        }

        [Test]
        public void InvalidValueIsRejectedAndRemovalCleansUp()
        {
            _stack.Attributes.SetInt("othermod:value", 42);
            Assert.Throws<ArgumentException>(() => Store().Set(_quality, -1f));
            Store().Set(_quality, 1.5f);
            Assert.Multiple(() =>
            {
                Assert.That(Store().Remove(_quality.Code), Is.True);
                Assert.That(_stack.Attributes.HasAttribute("attributeslib"), Is.False);
                Assert.That(_stack.Attributes.GetInt("othermod:value"), Is.EqualTo(42));
            });
        }

        [Test]
        public void UnknownVersionCannotBeOverwritten()
        {
            TreeAttribute storage = new();
            storage.SetInt("version", 99);
            _stack.Attributes["attributeslib"] = storage;
            Assert.Throws<InvalidOperationException>(() => Store().Set(_quality, 2f));
            Assert.That(storage.GetInt("version"), Is.EqualTo(99));
        }

        [Test]
        public void WrongTargetIsRejected()
        {
            AttributeDefinition<int> definition = new("test:entity", 1, AttributeTarget.Entity, AttributeTransferPolicy.Copy, null);
            _registry.Register(definition);
            Assert.Throws<InvalidOperationException>(() => Store().Set(definition, 2));
        }
    }
}
