using AttributesLib.Definitions;
using AttributesLib.Processing;
using AttributesLib.Registry;
using AttributesLib.Requirements;
using AttributesLib.Serialization;
using AttributesLib.Storage;
using AttributesLib.Transfers;
using AttributesLib.Transfers.Handlers;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class ProcessingTests
    {
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;
        private AttributeTransferService _transfers = null!;
        private ProcessingService _processing = null!;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _serializers = new();
            BuiltInSerializers.Register(_serializers);
            AttributeTransferHandlerRegistry handlers = new();
            BuiltInTransferHandlers.Register(handlers);
            _transfers = new(_registry, handlers);
            _processing = new(_transfers, Store);
        }

        private ItemStackAttributeStore Store(ItemStack stack) => new(_registry, _serializers, stack);

        private static ItemStack Stack(int id, int quantity) => new(new Item { ItemId = id }, quantity);

        [Test]
        public void OperationOverridesAndFallbackAreUsed()
        {
            AttributeDefinition<float> quality = new("test:quality", 1, AttributeTarget.ItemStack,
                AttributeTransferPolicy.Copy, transferPolicies: new Dictionary<AttributeTransferKind, AttributeTransferPolicy>
                {
                    [AttributeTransferKind.Processing] = AttributeTransferPolicy.WeightedAverage,
                    [AttributeTransferKind.Crafting] = AttributeTransferPolicy.Discard
                });
            _registry.Register(quality);
            ItemStack first = Stack(1, 20);
            ItemStack second = Stack(2, 50);
            ItemStack result = Stack(3, 1);
            Store(first).Set(quality, 1);
            Store(second).Set(quality, 1.4f);
            _processing.Apply(new("test:mill", [new(first, 3), new(second, 1)], result));
            Assert.Multiple(() =>
            {
                Assert.That(Store(result).Get(quality), Is.EqualTo(1.1f).Within(0.00001f));
                Assert.That(first.StackSize, Is.EqualTo(20));
                Assert.That(second.StackSize, Is.EqualTo(50));
            });
            ItemStack discarded = Stack(4, 1);
            _transfers.TransferAll(new([new(Store(second))], Store(discarded), AttributeTransferKind.Crafting));
            Assert.That(Store(discarded).Contains(quality.Code), Is.False);
            _transfers.TransferAll(new([new(Store(second))], Store(discarded), AttributeTransferKind.Repair));
            Assert.That(Store(discarded).Get(quality), Is.EqualTo(1.4f));
        }

        [Test]
        public void OverrideCanEnableTransferWhenFallbackDiscards()
        {
            AttributeDefinition<int> quality = new("test:quality", 0, AttributeTarget.ItemStack,
                AttributeTransferPolicy.Discard, transferPolicies: new Dictionary<AttributeTransferKind, AttributeTransferPolicy>
                {
                    [AttributeTransferKind.Processing] = AttributeTransferPolicy.Copy
                });
            _registry.Register(quality);
            ItemStack source = Stack(1, 2);
            ItemStack destination = Stack(2, 1);
            Store(source).Set(quality, 8);
            _processing.Apply(new("test:mill", [new(source, 1)], destination));
            Assert.That(Store(destination).Get(quality), Is.EqualTo(8));
        }

        [Test]
        public void InvalidQuantityLeavesProductUnchanged()
        {
            ItemStack source = Stack(1, 2);
            ItemStack output = Stack(2, 1);
            Assert.Throws<ArgumentException>(() => _processing.Apply(new("test:mill", [new(source, 3)], output)));
            Assert.That(output.Attributes.HasAttribute("attributeslib"), Is.False);
        }

        [Test]
        public void CustomPolicyReceivesProcessingCode()
        {
            AttributeDefinition<string> quality = new("test:machine", "", AttributeTarget.ItemStack,
                AttributeTransferPolicy.Discard, customTransfer: context => context.ProcessingCode ?? "",
                transferPolicies: new Dictionary<AttributeTransferKind, AttributeTransferPolicy>
                {
                    [AttributeTransferKind.Processing] = AttributeTransferPolicy.Custom
                });
            _registry.Register(quality);
            ItemStack output = Stack(2, 1);
            _processing.Apply(new("test:mill", [new(Stack(1, 1), 1)], output));
            Assert.That(Store(output).Get(quality), Is.EqualTo("test:mill"));
        }

        [Test]
        public void JsonPolicyOverridesAreValidated()
        {
            List<string> warnings = [];
            JsonAttributeDefinitionLoader loader = new(_registry, new ModRequirementEvaluator(_ => false));
            Assert.Multiple(() =>
            {
                Assert.That(loader.Load("""
            [
              {"code":"quality","type":"float","defaultValue":1,"targets":["ItemStack"],
               "transferPolicies":{"Processing":"WeightedAverage","Crafting":"Discard"}},
              {"code":"bad","type":"string","defaultValue":"x","targets":["ItemStack"],
               "transferPolicies":{"Processing":"Sum"}}
            ]
            """, "test", warnings.Add), Is.EqualTo(1));
                Assert.That(_registry.TryGet("test:quality", out AttributeDefinition<float>? definition), Is.True);
                Assert.That(definition!.GetTransferPolicy(AttributeTransferKind.Processing), Is.EqualTo(AttributeTransferPolicy.WeightedAverage));
                Assert.That(warnings, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void NativeTreePayloadRoundTripsWithoutLibraryTypeRegistration()
        {
            TreeAttribute tree = new();
            tree.SetString("text", "quality");
            tree.SetFloat("quality", 1.25f);
            NativeAttributePayload.Validate(tree);
            TreeAttribute restored = AttributeTreePersistence.Decode(AttributeTreePersistence.Encode(tree));
            Assert.That(restored.GetFloat("quality"), Is.EqualTo(1.25f));
        }

        [Test]
        public void EmbeddedItemStacksAreRejectedBeforePersistence()
        {
            TreeAttribute tree = new();
            tree["item"] = new ItemstackAttribute(Stack(1, 1));
            Assert.Throws<ArgumentException>(() => NativeAttributePayload.Validate(tree));
        }
    }
}
