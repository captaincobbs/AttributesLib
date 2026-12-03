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
        private AttributeRegistry registry = null!;
        private AttributeSerializerRegistry serializers = null!;
        private AttributeDefinition<float> quality = null!;
        private ItemStack stack = null!;

        [SetUp]
        public void Setup()
        {
            registry = new();
            serializers = new();
            BuiltInSerializers.Register(serializers);
            quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, value => float.IsFinite(value) && value >= 0);
            registry.Register(quality);
            stack = new ItemStack();
            stack.Attributes = new TreeAttribute();
        }

        private ItemStackAttributeStore Store() => new(registry, serializers, stack);

        [Test]
        public void MissingAttributeReturnsDefaultWithoutAllocating()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Store().TryGet(quality, out float value), Is.False);
                Assert.That(value, Is.EqualTo(1f));
                Assert.That(stack.Attributes.HasAttribute("attributeslib"), Is.False);
            });
        }

        [Test]
        public void ValuesSurviveReopeningAndBinaryRoundTrip()
        {
            Store().Set(quality, 1.25f);
            Assert.That(Store().Get(quality), Is.EqualTo(1.25f));
            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);
            stack.Attributes.ToBytes(writer);
            stream.Position = 0;
            using BinaryReader reader = new(stream);
            TreeAttribute restored = new();
            restored.FromBytes(reader);
            stack.Attributes = restored;
            Assert.That(Store().Get(quality), Is.EqualTo(1.25f));
        }

        [Test]
        public void WrongStoredTypeFallsBackWithoutDestroyingData()
        {
            Store().Set(quality, 1.25f);
            ITreeAttribute values = stack.Attributes.GetTreeAttribute("attributeslib").GetTreeAttribute("values");
            values[quality.Code] = new StringAttribute("old-format");
            Assert.Multiple(() =>
            {
                Assert.That(Store().TryGet(quality, out float value), Is.False);
                Assert.That(value, Is.EqualTo(1f));
                Assert.That(values[quality.Code], Is.TypeOf<StringAttribute>());
            });
        }

        [Test]
        public void InvalidValueIsRejectedAndRemovalCleansUp()
        {
            stack.Attributes.SetInt("othermod:value", 42);
            Assert.Throws<ArgumentException>(() => Store().Set(quality, -1f));
            Store().Set(quality, 1.5f);
            Assert.Multiple(() =>
            {
                Assert.That(Store().Remove(quality.Code), Is.True);
                Assert.That(stack.Attributes.HasAttribute("attributeslib"), Is.False);
                Assert.That(stack.Attributes.GetInt("othermod:value"), Is.EqualTo(42));
            });
        }

        [Test]
        public void UnknownVersionCannotBeOverwritten()
        {
            TreeAttribute storage = new();
            storage.SetInt("version", 99);
            stack.Attributes["attributeslib"] = storage;
            Assert.Throws<InvalidOperationException>(() => Store().Set(quality, 2f));
            Assert.That(storage.GetInt("version"), Is.EqualTo(99));
        }

        [Test]
        public void WrongTargetIsRejected()
        {
            AttributeDefinition<int> definition = new("test:entity", 1, AttributeTarget.Entity, AttributeTransferPolicy.Copy, null);
            registry.Register(definition);
            Assert.Throws<InvalidOperationException>(() => Store().Set(definition, 2));
        }
    }
}
