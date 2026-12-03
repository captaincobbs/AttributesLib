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
        private ItemStack stack = null!;
        private AttributeDefinition<float> quality = null!;
        private AttributeRegistry registry = null!;
        private AttributeSerializerRegistry serializers = null!;

        [SetUp]
        public void Setup()
        {
            stack = new ItemStack { Attributes = new TreeAttribute() };
            registry = new();
            serializers = new();
            BuiltInSerializers.Register(serializers);
            quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, value => float.IsFinite(value) && value >= 0);
            registry.Register(quality);
        }

        private ItemStackAttributeStore Store() => new(registry, serializers, stack);

        [Test]
        public void SourceReplacementAndOtherSourcesCoexist()
        {
            ItemStackAttributeStore store = Store();
            store.SetModifier(quality, new("test:a", AttributeOperation.Percent, 0.25f));
            store.SetModifier(quality, new("test:a", AttributeOperation.Percent, 0.5f));
            store.SetModifier(quality, new("test:b", AttributeOperation.Percent, 0.25f));
            Assert.Multiple(() =>
            {
                Assert.That(store.GetModifiers(quality), Has.Count.EqualTo(2));
                Assert.That(store.GetEffective(quality), Is.EqualTo(1.75f));
                Assert.That(store.Get(quality), Is.EqualTo(1f));
            });
        }

        [Test]
        public void BinaryRoundTripPreservesPriorityAndValue()
        {
            Store().SetModifier(quality, new("test:a", AttributeOperation.Multiply, 1.25f, 7));
            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);
            stack.Attributes.ToBytes(writer);
            stream.Position = 0;
            using BinaryReader reader = new(stream);
            TreeAttribute restored = new();
            restored.FromBytes(reader);
            stack.Attributes = restored;
            Assert.That(Store().GetModifiers(quality).Single(), Is.EqualTo(new AttributeModifier<float>("test:a", AttributeOperation.Multiply, 1.25f, 7)));
        }

        [Test]
        public void BaseAndModifiersAreIndependentAndCleanUp()
        {
            ItemStackAttributeStore store = Store();
            store.Set(quality, 2f);
            store.SetModifier(quality, new("test:a", AttributeOperation.Multiply, 2f));
            Assert.Multiple(() =>
            {
                Assert.That(store.Remove(quality.Code), Is.True);
                Assert.That(store.GetEffective(quality), Is.EqualTo(2f));
            });
            store.Set(quality, 3f);
            Assert.Multiple(() =>
            {
                Assert.That(store.RemoveModifier(quality, "test:a"), Is.True);
                Assert.That(store.GetEffective(quality), Is.EqualTo(3f));
                Assert.That(store.Remove(quality.Code), Is.True);
                Assert.That(stack.Attributes.HasAttribute("attributeslib"), Is.False);
            });
        }

        [Test]
        public void InvalidOperandIsRejectedButNegativeAdditionIsAllowed()
        {
            ItemStackAttributeStore store = Store();
            Assert.Throws<ArgumentOutOfRangeException>(() => store.SetModifier(quality, new("test:a", AttributeOperation.Add, float.NaN)));
            store.SetModifier(quality, new("test:a", AttributeOperation.Add, -2f));
            Assert.That(store.GetEffective(quality), Is.EqualTo(1f));
        }
    }
}
