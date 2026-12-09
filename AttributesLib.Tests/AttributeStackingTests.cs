using AttributesLib.Definitions;
using AttributesLib.Registry;
using AttributesLib.Requirements;
using AttributesLib.Serialization;
using AttributesLib.Stacking;
using AttributesLib.Storage;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class AttributeStackingTests
    {
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;
        private AttributeStackingService _stacking = null!;
        private Item _item = null!;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _serializers = new();
            BuiltInSerializers.Register(_serializers);
            _stacking = new(_registry, _serializers);
            _item = new Item { ItemId = 123, Code = new AssetLocation("test", "grain") };
        }

        private ItemStackAttributeStore Store(ItemStack stack) => new(_registry, _serializers, stack);
        private ItemStack Stack(int count) => new(_item, count);

        private AttributeDefinition<T> Define<T>(T value, AttributeStackingPolicy policy,
            System.Func<T, bool>? validator = null, System.Func<AttributeStackingContext<T>, T>? custom = null)
        {
            AttributeDefinition<T> definition = new("test:quality", value, AttributeTarget.ItemStack,
                AttributeTransferPolicy.WeightedAverage, validator, stackingPolicy: policy, customStacking: custom);
            _registry.Register(definition);
            return definition;
        }

        [Test]
        public void UnequalValuesCannotMergeByDefault()
        {
            AttributeDefinition<float> definition = Define(1f, AttributeStackingPolicy.RequireEqual);
            ItemStack sink = Stack(20);
            ItemStack source = Stack(10);
            Store(source).Set(definition, 1.3f);
            Assert.Multiple(() =>
            {
                Assert.That(_stacking.TryPlan(sink, source, 10, out _), Is.False);
                Assert.That(Store(source).Get(definition), Is.EqualTo(1.3f));
                Assert.That(sink.Attributes.HasAttribute("attributeslib"), Is.False);
            });
        }

        [Test]
        public void PartialMergeUsesActualMovedQuantityAndPreservesSource()
        {
            AttributeDefinition<float> definition = Define(1f, AttributeStackingPolicy.WeightedAverage);
            ItemStack sink = Stack(20);
            ItemStack source = Stack(10);
            Store(source).Set(definition, 1.3f);
            sink.Attributes.SetString("othermod:data", "preserve");
            AttributeStackingPlan? plan = null;
            Assert.Multiple(() =>
            {
                Assert.That(_stacking.TryPlan(sink, source, 5, out plan), Is.True);
                Assert.That(sink.Attributes.HasAttribute("attributeslib"), Is.False);
            });
            plan!.ApplyTo(sink);
            Assert.Multiple(() =>
            {
                Assert.That(Store(sink).Get(definition), Is.EqualTo(1.06f).Within(0.000001f));
                Assert.That(Store(source).Get(definition), Is.EqualTo(1.3f));
                Assert.That(source.StackSize, Is.EqualTo(10));
                Assert.That(sink.StackSize, Is.EqualTo(20));
                Assert.That(sink.Attributes.GetString("othermod:data"), Is.EqualTo("preserve"));
            });
        }

        [TestCase(AttributeStackingPolicy.Highest, 3)]
        [TestCase(AttributeStackingPolicy.Lowest, 1)]
        [TestCase(AttributeStackingPolicy.Ignore, 1)]
        [TestCase(AttributeStackingPolicy.WeightedAverage, 2)]
        public void IntegerPoliciesRetainTheirType(AttributeStackingPolicy policy, int expected)
        {
            AttributeDefinition<int> definition = Define(1, policy);
            ItemStack sink = Stack(10);
            ItemStack source = Stack(10);
            Store(source).Set(definition, 3);
            Assert.That(_stacking.TryPlan(sink, source, 10, out AttributeStackingPlan? plan), Is.True);
            plan!.ApplyTo(sink);
            Assert.That(Store(sink).Get(definition), Is.EqualTo(expected));
        }

        [Test]
        public void EqualResolvedValuesPreserveExplicitInstanceOverride()
        {
            AttributeDefinition<float> definition = Define(1f, AttributeStackingPolicy.RequireEqual);
            ItemStack sink = Stack(5);
            ItemStack source = Stack(5);
            Store(source).Set(definition, 1f);
            Assert.That(_stacking.TryPlan(sink, source, 5, out AttributeStackingPlan? plan), Is.True);
            plan!.ApplyTo(sink);
            Assert.Multiple(() =>
            {
                Assert.That(Store(sink).TryGetStored(definition, out float stored), Is.True);
                Assert.That(stored, Is.EqualTo(1f));
            });
        }

        [Test]
        public void DifferentModifiersAndUnknownDataPreventMerge()
        {
            AttributeDefinition<float> definition = Define(1f, AttributeStackingPolicy.WeightedAverage);
            ItemStack sink = Stack(5);
            ItemStack source = Stack(5);
            Store(source).Set(definition, 2f);
            Store(source).SetModifier(definition, new("test:bonus", AttributeOperation.Add, 0.5f));
            Assert.That(_stacking.TryPlan(sink, source, 5, out _), Is.False);
            Store(source).RemoveModifier(definition, "test:bonus");
            source.Attributes.GetTreeAttribute("attributeslib").GetTreeAttribute("values").SetString("unknown:quality", "preserve");
            Assert.That(_stacking.TryPlan(sink, source, 5, out _), Is.False);
        }

        [Test]
        public void CustomPolicyMustReturnValidValue()
        {
            AttributeDefinition<float> definition = Define(1f, AttributeStackingPolicy.Custom, value => value <= 3, context => context.SourceValue + context.MovedQuantity);
            ItemStack sink = Stack(5);
            ItemStack source = Stack(5);
            Store(source).Set(definition, 2f);
            AttributeStackingPlan? plan = null;
            Assert.Multiple(() =>
            {
                Assert.That(_stacking.TryPlan(sink, source, 3, out _), Is.False);
                Assert.That(_stacking.TryPlan(sink, source, 1, out plan), Is.True);
            });
            plan!.ApplyTo(sink);
            Assert.That(Store(sink).Get(definition), Is.EqualTo(3f));
        }

        [Test]
        public void LargeIntegerWeightedAverageRetainsPrecision()
        {
            AttributeDefinition<long> definition = Define(1L, AttributeStackingPolicy.WeightedAverage);
            ItemStack sink = Stack(1);
            ItemStack source = Stack(1);
            Store(sink).Set(definition, long.MaxValue - 2);
            Store(source).Set(definition, long.MaxValue);
            Assert.That(_stacking.TryPlan(sink, source, 1, out AttributeStackingPlan? plan), Is.True);
            plan!.ApplyTo(sink);
            Assert.That(Store(sink).Get(definition), Is.EqualTo(long.MaxValue - 1));
        }

        [Test]
        public void AStalePlanCannotOverwriteNewerAttributes()
        {
            AttributeDefinition<float> definition = Define(1f, AttributeStackingPolicy.WeightedAverage);
            ItemStack sink = Stack(5);
            ItemStack source = Stack(5);
            Store(source).Set(definition, 2f);
            Assert.That(_stacking.TryPlan(sink, source, 5, out AttributeStackingPlan? plan), Is.True);
            Store(sink).Set(definition, 1.5f);
            Assert.Throws<InvalidOperationException>(() => plan!.ApplyTo(sink));
            Assert.That(Store(sink).Get(definition), Is.EqualTo(1.5f));
        }

        [Test]
        public void VanillaSplitCopiesInstanceAttributes()
        {
            AttributeDefinition<float> definition = Define(1f, AttributeStackingPolicy.WeightedAverage);
            ItemStack stack = Stack(10);
            Store(stack).Set(definition, 1.3f);
            DummySlot slot = new(stack);
            ItemStack split = slot.TakeOut(3);
            Assert.Multiple(() =>
            {
                Assert.That(split.StackSize, Is.EqualTo(3));
                Assert.That(slot.StackSize, Is.EqualTo(7));
                Assert.That(Store(split).Get(definition), Is.EqualTo(1.3f));
            });
            Store(split).Set(definition, 2f);
            Assert.That(Store(stack).Get(definition), Is.EqualTo(1.3f));
        }

        [Test]
        public void UnknownVersionIsNotDiscarded()
        {
            AttributeDefinition<float> definition = Define(1f, AttributeStackingPolicy.WeightedAverage);
            ItemStack sink = Stack(5);
            ItemStack source = Stack(5);
            Store(source).Set(definition, 2f);
            source.Attributes.GetTreeAttribute("attributeslib").SetInt("version", 99);
            Assert.That(_stacking.TryPlan(sink, source, 5, out _), Is.False);
        }

        [Test]
        public void JsonDefinitionSupportsStackingPolicy()
        {
            List<string> warnings = [];
            JsonAttributeDefinitionLoader loader = new(_registry, new ModRequirementEvaluator(_ => false));
            Assert.Multiple(() =>
            {
                Assert.That(loader.Load("""
            [{"code":"quality","type":"float","defaultValue":1,"targets":["ItemStack"],
              "transferPolicy":"Copy","stackingPolicy":"WeightedAverage"}]
            """, "test", warnings.Add), Is.EqualTo(1));
                Assert.That(_registry.TryGet("test:quality", out AttributeDefinition<float>? definition), Is.True);
                Assert.That(definition!.StackingPolicy, Is.EqualTo(AttributeStackingPolicy.WeightedAverage));
                Assert.That(definition.TransferPolicy, Is.EqualTo(AttributeTransferPolicy.Copy));
                Assert.That(warnings, Is.Empty);
            });
        }
    }
}
