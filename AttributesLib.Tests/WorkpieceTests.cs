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
        private AttributeRegistry registry = null!;
        private AttributeSerializerRegistry serializers = null!;
        private WorkpieceService workpieces = null!;
        private AttributeDefinition<float> quality = null!;
        private Item material = null!;
        private Item carrier = null!;
        private Item product = null!;

        [SetUp]
        public void SetUp()
        {
            registry = new();
            serializers = new();
            BuiltInSerializers.Register(serializers);
            AttributeTransferHandlerRegistry handlers = new();
            BuiltInTransferHandlers.Register(handlers);
            workpieces = new(registry, new ProcessingService(new AttributeTransferService(registry, handlers), Store));
            quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.WeightedAverage);
            registry.Register(quality);
            material = new Item { ItemId = 1, Code = new AssetLocation("test", "material") };
            carrier = new Item { ItemId = 2, Code = new AssetLocation("test", "workpiece") };
            product = new Item { ItemId = 3, Code = new AssetLocation("test", "product") };
        }

        private ItemStackAttributeStore Store(ItemStack stack) => new(registry, serializers, stack);
        private CollectibleObject? Resolve(string code, EnumItemClass itemClass) =>
            code == material.Code.ToString() && itemClass == EnumItemClass.Item ? material : null;

        [Test]
        public void MaterialContributionsPersistAndUseExactQuantities()
        {
            ItemStack first = new(material, 5);
            ItemStack second = new(material, 4);
            Store(first).Set(quality, 1.2f);
            Store(second).Set(quality, 1.4f);
            ItemStack unfinished = new(carrier, 1);
            workpieces.Record("game:smithing", unfinished, first, 1);
            workpieces.Record("game:smithing", unfinished, second, 2);
            TreeAttribute saved = AttributeTreePersistence.Decode(AttributeTreePersistence.Encode((TreeAttribute)unfinished.Attributes));
            ItemStack restored = new(carrier, 1) { Attributes = saved };
            ItemStack finished = new(product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(workpieces.Complete("game:smithing", restored, finished, Resolve), Is.True);
                Assert.That(Store(finished).Get(quality), Is.EqualTo(4f / 3f).Within(0.00001f));
                Assert.That(workpieces.HasContributions(finished), Is.False);
                Assert.That(first.StackSize, Is.EqualTo(5));
                Assert.That(second.StackSize, Is.EqualTo(4));
            });
        }

        [Test]
        public void ResumingClonedWorkpieceDoesNotDoubleCount()
        {
            ItemStack raw = new(material, 1);
            ItemStack unfinished = new(carrier, 1);
            Store(raw).Set(quality, 1.2f);
            workpieces.Record("game:smithing", unfinished, raw, 1);
            ItemStack resumed = unfinished.Clone();
            workpieces.Record("game:smithing", resumed, unfinished, 1, resumeExisting: true);
            Store(raw).Set(quality, 1.4f);
            workpieces.Record("game:smithing", resumed, raw, 1);
            ItemStack output = new(product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(workpieces.Complete("game:smithing", resumed, output, Resolve), Is.True);
                Assert.That(Store(output).Get(quality), Is.EqualTo(1.3f).Within(0.00001f));
            });
        }

        [Test]
        public void UnmarkedMaterialStillContributesDefaultWeight()
        {
            ItemStack raw = new(material, 2);
            ItemStack unfinished = new(carrier, 1);
            workpieces.Record("game:clayforming", unfinished, raw, 1);
            Store(raw).Set(quality, 1.6f);
            workpieces.Record("game:clayforming", unfinished, raw, 1);
            ItemStack output = new(product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(workpieces.Complete("game:clayforming", unfinished, output, Resolve), Is.True);
                Assert.That(Store(output).Get(quality), Is.EqualTo(1.3f).Within(0.00001f));
            });
        }

        [Test]
        public void MissingMaterialDoesNotSilentlyChangeWeights()
        {
            ItemStack raw = new(material, 1);
            Store(raw).Set(quality, 1.5f);
            ItemStack unfinished = new(carrier, 1);
            workpieces.Record("game:smithing", unfinished, raw, 1);
            ItemStack output = new(product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(workpieces.Complete("game:smithing", unfinished, output, (_, _) => null), Is.False);
                Assert.That(output.Attributes.HasAttribute("attributeslib"), Is.False);
            });
        }

        [Test]
        public void KnappingUsesSingleNativeMaterialWithoutLedger()
        {
            ItemStack raw = new(material, 1);
            Store(raw).Set(quality, 1.4f);
            ItemStack output = new(product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(workpieces.Complete("game:knapping", raw, output, Resolve), Is.True);
                Assert.That(Store(output).Get(quality), Is.EqualTo(1.4f));
            });
        }

        [Test]
        public void DirectWorkmanshipSurvivesAlongsideMaterialQuality()
        {
            AttributeDefinition<float> workmanship = new("test:workmanship", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            registry.Register(workmanship);
            ItemStack raw = new(material, 1);
            Store(raw).Set(quality, 1.4f);
            ItemStack unfinished = new(carrier, 1);
            workpieces.Record("game:smithing", unfinished, raw, 1);
            Store(unfinished).Set(workmanship, 1.8f);
            ItemStack output = new(product, 1);
            Assert.Multiple(() =>
            {
                Assert.That(workpieces.Complete("game:smithing", unfinished, output, Resolve), Is.True);
                Assert.That(Store(output).Get(quality), Is.EqualTo(1.4f));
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
            ItemStack unfinished = new(carrier, 1);
            service.Record("game:smithing", unfinished, new ItemStack(material, 1), 1);
            Assert.That(service.HasContributions(unfinished), Is.False);
        }

        [Test]
        public void IncompatibleProcessCannotImportRecordedData()
        {
            ItemStack unfinished = new(carrier, 1);
            workpieces.Record("game:smithing", unfinished, new ItemStack(material, 1), 1);
            Assert.Throws<ArgumentException>(() => workpieces.Record("game:clayforming", new ItemStack(carrier, 1), unfinished, 1));
        }
    }

}
