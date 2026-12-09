using AttributesLib.Definitions;
using AttributesLib.Extensions;
using AttributesLib.Modifiers;
using AttributesLib.Registry;
using AttributesLib.Serialization;
using AttributesLib.Storage;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class AttributeModifierPersistenceTests
    {
        private ItemStack _stack = null!;
        private AttributeDefinition<float> _quality = null!;
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;

        [SetUp]
        public void Setup()
        {
            _stack = new ItemStack { Attributes = new TreeAttribute() };
            _registry = new();
            _serializers = new();
            BuiltInSerializers.Register(_serializers);
            _quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, value => float.IsFinite(value) && value >= 0);
            _registry.Register(_quality);
        }

        private ItemStackAttributeStore Store() => new(_registry, _serializers, _stack);

        [Test]
        public void SourceReplacementAndOtherSourcesCoexist()
        {
            ItemStackAttributeStore store = Store();
            store.SetModifier(_quality, new("test:a", AttributeOperation.Percent, 0.25f));
            store.SetModifier(_quality, new("test:a", AttributeOperation.Percent, 0.5f));
            store.SetModifier(_quality, new("test:b", AttributeOperation.Percent, 0.25f));
            Assert.Multiple(() =>
            {
                Assert.That(store.GetModifiers(_quality), Has.Count.EqualTo(2));
                Assert.That(store.GetEffective(_quality), Is.EqualTo(1.75f));
                Assert.That(store.Get(_quality), Is.EqualTo(1f));
            });
        }

        [Test]
        public void BinaryRoundTripPreservesPriorityAndValue()
        {
            Store().SetModifier(_quality, new("test:a", AttributeOperation.Multiply, 1.25f, 7));
            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);
            _stack.Attributes.ToBytes(writer);
            stream.Position = 0;
            using BinaryReader reader = new(stream);
            TreeAttribute restored = new();
            restored.FromBytes(reader);
            _stack.Attributes = restored;
            Assert.That(Store().GetModifiers(_quality).Single(), Is.EqualTo(new AttributeModifier<float>("test:a", AttributeOperation.Multiply, 1.25f, 7)));
        }

        [Test]
        public void BaseAndModifiersAreIndependentAndCleanUp()
        {
            ItemStackAttributeStore store = Store();
            store.Set(_quality, 2f);
            store.SetModifier(_quality, new("test:a", AttributeOperation.Multiply, 2f));
            Assert.Multiple(() =>
            {
                Assert.That(store.Remove(_quality.Code), Is.True);
                Assert.That(store.GetEffective(_quality), Is.EqualTo(2f));
            });
            store.Set(_quality, 3f);
            Assert.Multiple(() =>
            {
                Assert.That(store.RemoveModifier(_quality, "test:a"), Is.True);
                Assert.That(store.GetEffective(_quality), Is.EqualTo(3f));
                Assert.That(store.Remove(_quality.Code), Is.True);
                Assert.That(_stack.Attributes.HasAttribute("attributeslib"), Is.False);
            });
        }

        [Test]
        public void InvalidOperandIsRejectedButNegativeAdditionIsAllowed()
        {
            ItemStackAttributeStore store = Store();
            Assert.Throws<ArgumentOutOfRangeException>(() => store.SetModifier(_quality, new("test:a", AttributeOperation.Add, float.NaN)));
            store.SetModifier(_quality, new("test:a", AttributeOperation.Add, -2f));
            Assert.That(store.GetEffective(_quality), Is.EqualTo(1f));
        }
    }
}
