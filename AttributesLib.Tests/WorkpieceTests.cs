using AttributesLib.Definitions;
using AttributesLib.Processing;
using AttributesLib.Registry;
using AttributesLib.Serialization;
using AttributesLib.Storage;
using AttributesLib.Transfers;
using AttributesLib.Transfers.Handlers;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class WorkpieceTests
    {
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;
        private WorkpieceService _workpieces = null!;
        private AttributeDefinition<float> _quality = null!;
        private Item _material = null!;
        private Item _carrier = null!;
        private Item _product = null!;

        [SetUp]
        public void SetUp()
        {
            _registry = new();
            _serializers = new();
            BuiltInSerializers.Register(_serializers);
            AttributeTransferHandlerRegistry handlers = new();
            BuiltInTransferHandlers.Register(handlers);
            _workpieces = new(_registry, new ProcessingService(new AttributeTransferService(_registry, handlers), Store));
            _quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.WeightedAverage);
            _registry.Register(_quality);
            _material = new Item { ItemId = 1, Code = new AssetLocation("test", "material") };
            _carrier = new Item { ItemId = 2, Code = new AssetLocation("test", "workpiece") };
            _product = new Item { ItemId = 3, Code = new AssetLocation("test", "product") };
        }

        private ItemStackAttributeStore Store(ItemStack stack) => new(_registry, _serializers, stack);
        private CollectibleObject? Resolve(string code, EnumItemClass itemClass) =>
            code == _material.Code.ToString() && itemClass == EnumItemClass.Item ? _material : null;

        [Test]
        public void MaterialContributionsPersistAndUseExactQuantities()
        {
            ItemStack first = new(_material, 5);
            ItemStack second = new(_material, 4);
            Store(first).Set(_quality, 1.2f);
            Store(second).Set(_quality, 1.4f);
            ItemStack unfinished = new(_carrier, 1);
            _workpieces.Record("game:smithing", unfinished, first, 1);
            _workpieces.Record("game:smithing", unfinished, second, 2);
            TreeAttribute saved = AttributeTreePersistence.Decode(AttributeTreePersistence.Encode((TreeAttribute)unfinished.Attributes));
            ItemStack restored = new(_carrier, 1) { Attributes = saved };
            ItemStack finished = new(_product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(_workpieces.Complete("game:smithing", restored, finished, Resolve), Is.True);
                Assert.That(Store(finished).Get(_quality), Is.EqualTo(4f / 3f).Within(0.00001f));
                Assert.That(_workpieces.HasContributions(finished), Is.False);
                Assert.That(first.StackSize, Is.EqualTo(5));
                Assert.That(second.StackSize, Is.EqualTo(4));
            });
        }

        [Test]
        public void ResumingClonedWorkpieceDoesNotDoubleCount()
        {
            ItemStack raw = new(_material, 1);
            ItemStack unfinished = new(_carrier, 1);
            Store(raw).Set(_quality, 1.2f);
            _workpieces.Record("game:smithing", unfinished, raw, 1);
            ItemStack resumed = unfinished.Clone();
            _workpieces.Record("game:smithing", resumed, unfinished, 1, resumeExisting: true);
            Store(raw).Set(_quality, 1.4f);
            _workpieces.Record("game:smithing", resumed, raw, 1);
            ItemStack output = new(_product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(_workpieces.Complete("game:smithing", resumed, output, Resolve), Is.True);
                Assert.That(Store(output).Get(_quality), Is.EqualTo(1.3f).Within(0.00001f));
            });
        }

        [Test]
        public void UnmarkedMaterialStillContributesDefaultWeight()
        {
            ItemStack raw = new(_material, 2);
            ItemStack unfinished = new(_carrier, 1);
            _workpieces.Record("game:clayforming", unfinished, raw, 1);
            Store(raw).Set(_quality, 1.6f);
            _workpieces.Record("game:clayforming", unfinished, raw, 1);
            ItemStack output = new(_product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(_workpieces.Complete("game:clayforming", unfinished, output, Resolve), Is.True);
                Assert.That(Store(output).Get(_quality), Is.EqualTo(1.3f).Within(0.00001f));
            });
        }

        [Test]
        public void MissingMaterialDoesNotSilentlyChangeWeights()
        {
            ItemStack raw = new(_material, 1);
            Store(raw).Set(_quality, 1.5f);
            ItemStack unfinished = new(_carrier, 1);
            _workpieces.Record("game:smithing", unfinished, raw, 1);
            ItemStack output = new(_product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(_workpieces.Complete("game:smithing", unfinished, output, (_, _) => null), Is.False);
                Assert.That(output.Attributes.HasAttribute("attributeslib"), Is.False);
            });
        }

        [Test]
        public void KnappingUsesSingleNativeMaterialWithoutLedger()
        {
            ItemStack raw = new(_material, 1);
            Store(raw).Set(_quality, 1.4f);
            ItemStack output = new(_product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(_workpieces.Complete("game:knapping", raw, output, Resolve), Is.True);
                Assert.That(Store(output).Get(_quality), Is.EqualTo(1.4f));
            });
        }

        [Test]
        public void DirectWorkmanshipSurvivesAlongsideMaterialQuality()
        {
            AttributeDefinition<float> workmanship = new("test:workmanship", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            _registry.Register(workmanship);
            ItemStack raw = new(_material, 1);
            Store(raw).Set(_quality, 1.4f);
            ItemStack unfinished = new(_carrier, 1);
            _workpieces.Record("game:smithing", unfinished, raw, 1);
            Store(unfinished).Set(workmanship, 1.8f);
            ItemStack output = new(_product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(_workpieces.Complete("game:smithing", unfinished, output, Resolve), Is.True);
                Assert.That(Store(output).Get(_quality), Is.EqualTo(1.4f));
                Assert.That(Store(output).Get(workmanship), Is.EqualTo(1.8f));
            });
        }

        [Test]
        public void NoProcessingPoliciesDoNotAllocateLedger()
        {
            AttributeRegistry emptyRegistry = new();
            AttributeTransferHandlerRegistry handlers = new();
            BuiltInTransferHandlers.Register(handlers);
            WorkpieceService service = new(emptyRegistry, new ProcessingService(new AttributeTransferService(emptyRegistry, handlers), Store));
            ItemStack unfinished = new(_carrier, 1);
            service.Record("game:smithing", unfinished, new ItemStack(_material, 1), 1);
            Assert.That(service.HasContributions(unfinished), Is.False);
        }

        [Test]
        public void IncompatibleProcessCannotImportRecordedData()
        {
            ItemStack unfinished = new(_carrier, 1);
            _workpieces.Record("game:smithing", unfinished, new ItemStack(_material, 1), 1);
            Assert.Throws<ArgumentException>(() => _workpieces.Record("game:clayforming", new ItemStack(_carrier, 1), unfinished, 1));
        }
    }

}
