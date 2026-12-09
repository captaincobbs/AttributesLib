using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Registry;
using AttributesLib.Serialization;
using AttributesLib.Storage;
using AttributesLib.Transfers;
using AttributesLib.Transfers.Handlers;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class AttributeTransferTests
    {
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;
        private AttributeTransferHandlerRegistry _handlers = null!;
        private IAttributeTransferService _transfers = null!;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _serializers = new();
            _handlers = new();
            BuiltInSerializers.Register(_serializers);
            BuiltInTransferHandlers.Register(_handlers);
            _transfers = new AttributeTransferService(_registry, _handlers);
        }

        private ItemStackAttributeStore Store() => new(_registry, _serializers, new ItemStack { Attributes = new TreeAttribute() });

        private AttributeDefinition<T> Define<T>(string code, T value, AttributeTransferPolicy policy, System.Func<T, bool>? validator = null)
        {
            AttributeDefinition<T> definition = new(code, value, AttributeTarget.ItemStack, policy, validator);
            _registry.Register(definition);
            return definition;
        }

        [Test]
        public void MissingValuesContributeDefaultToWeightedAverage()
        {
            AttributeDefinition<float> quality = Define("test:quality", 1f, AttributeTransferPolicy.WeightedAverage);
            ItemStackAttributeStore first = Store();
            ItemStackAttributeStore ordinary = Store();
            ItemStackAttributeStore output = Store();
            first.Set(quality, 1.25f);
            Assert.Multiple(() =>
            {
                Assert.That(_transfers.Transfer(quality, new([new(first, 4), new(ordinary, 2)], output)), Is.True);
                Assert.That(output.Get(quality), Is.EqualTo(7f / 6f).Within(0.00001f));
                Assert.That(first.Get(quality), Is.EqualTo(1.25f));
            });
        }

        [Test]
        public void CopySkipsDefaultAndSupportsStrings()
        {
            AttributeDefinition<string> name = Define("test:name", "ordinary", AttributeTransferPolicy.Copy);
            ItemStackAttributeStore first = Store();
            ItemStackAttributeStore second = Store();
            ItemStackAttributeStore output = Store();
            second.Set(name, "prepared");
            Assert.Multiple(() =>
            {
                Assert.That(_transfers.Transfer(name, new([new(first), new(second)], output)), Is.True);
                Assert.That(output.Get(name), Is.EqualTo("prepared"));
            });
        }

        [Test]
        public void AssemblyCanMapDifferentAttributes()
        {
            AttributeDefinition<float> brick = Define("test:brick", 1f, AttributeTransferPolicy.Copy);
            AttributeDefinition<float> kiln = Define("test:kiln", 1f, AttributeTransferPolicy.Copy);
            ItemStackAttributeStore component = Store();
            ItemStackAttributeStore output = Store();
            component.Set(brick, 1.25f);
            Assert.Multiple(() =>
            {
                Assert.That(_transfers.Transfer(new AttributeTransferMapping<float>(brick, kiln, AttributeTransferPolicy.WeightedAverage), new([new(component, 2)], output, AttributeTransferKind.Assembly)), Is.True);
                Assert.That(output.Get(kiln), Is.EqualTo(1.25f));
                Assert.That(output.Contains(brick.Code), Is.False);
            });
        }

        [Test]
        public void MissingAndDiscardedValuesLeaveDestinationUntouched()
        {
            AttributeDefinition<float> quality = Define("test:quality", 1f, AttributeTransferPolicy.Copy);
            AttributeDefinition<int> ignored = Define("test:ignored", 0, AttributeTransferPolicy.Discard);
            ItemStackAttributeStore input = Store();
            ItemStackAttributeStore output = Store();
            input.Set(ignored, 2);
            Assert.Multiple(() =>
            {
                Assert.That(_transfers.Transfer(quality, new([new(input)], output)), Is.False);
                Assert.That(_transfers.Transfer(ignored, new([new(input)], output)), Is.False);
                Assert.That(output.Contains(quality.Code), Is.False);
                Assert.That(output.Contains(ignored.Code), Is.False);
            });
        }

        [Test]
        public void CustomCallbackCanComputeWithoutExplicitValues()
        {
            AttributeDefinition<string> definition = new("test:custom", "default", AttributeTarget.ItemStack, AttributeTransferPolicy.Custom, customTransfer: context => context.Kind.ToString());
            _registry.Register(definition);
            ItemStackAttributeStore output = Store();
            AttributeTransferService serviceWithoutHandlers = new(_registry, new AttributeTransferHandlerRegistry());
            Assert.Multiple(() =>
            {
                Assert.That(serviceWithoutHandlers.Transfer(definition, new([new(Store())], output, AttributeTransferKind.Processing)), Is.True);
                Assert.That(output.Get(definition), Is.EqualTo("Processing"));
            });
        }

        [Test]
        public void InvalidOutputAndInvalidWeightDoNotWrite()
        {
            AttributeDefinition<float> inputDefinition = Define("test:input", 1f, AttributeTransferPolicy.Copy);
            AttributeDefinition<float> outputDefinition = Define("test:output", 1f, AttributeTransferPolicy.Copy, value => value <= 2f);
            ItemStackAttributeStore input = Store();
            ItemStackAttributeStore output = Store();
            input.Set(inputDefinition, 3f);
            Assert.That(_transfers.Transfer(new AttributeTransferMapping<float>(inputDefinition, outputDefinition, AttributeTransferPolicy.Copy), new([new(input)], output)), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => _transfers.Transfer(inputDefinition, new([new(input, double.NaN)], output)));
            Assert.That(output.Contains(outputDefinition.Code), Is.False);
        }

        [Test]
        public void TransferAllUsesBaseValuesAndMultipleTypes()
        {
            AttributeDefinition<float> quality = Define("test:quality", 1f, AttributeTransferPolicy.Copy);
            AttributeDefinition<bool> flag = Define("test:flag", false, AttributeTransferPolicy.Copy);
            ItemStackAttributeStore input = Store();
            ItemStackAttributeStore output = Store();
            input.Set(quality, 1.25f);
            input.SetModifier(quality, new("test:bonus", AttributeOperation.Multiply, 2f));
            input.Set(flag, true);
            _transfers.TransferAll(new([new(input)], output));
            Assert.Multiple(() =>
            {
                Assert.That(output.Get(quality), Is.EqualTo(1.25f));
                Assert.That(output.Get(flag), Is.True);
                Assert.That(output.GetModifiers(quality), Is.Empty);
            });
        }
    }

}
