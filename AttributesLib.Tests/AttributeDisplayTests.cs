using System.Reflection;

using AttributesLib.Definitions;
using AttributesLib.Exceptions;
using AttributesLib.Lifecycle;
using AttributesLib.Presentation;
using AttributesLib.Registry;
using AttributesLib.Requirements;
using AttributesLib.Serialization;
using AttributesLib.Storage;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace AttributesLib.Tests
{
    [SetCulture("en-US")]
    internal sealed class AttributeDisplayTests
    {
        private AttributeRegistry registry = null!;
        private AttributeSerializerRegistry serializers = null!;
        private AttributeDisplayService displays = null!;
        private ItemStackAttributeStore store = null!;
        private AttributeDefinition<float> quality = null!;
        private List<string> warnings = null!;

        [SetUp]
        public void Setup()
        {
            registry = new();
            serializers = new();
            BuiltInSerializers.Register(serializers);
            warnings = [];
            displays = new(registry, key => key switch
            {
                "test:quality-name" => "Quality",
                "test:category" => "Craftsmanship",
                "test:description" => "Improves longevity",
                "test:seasoned-name" => "Seasoned",
                _ => null
            }, warnings.Add);
            quality = new("test:quality", 1f, AttributeTarget.ItemStack | AttributeTarget.Block, AttributeTransferPolicy.Copy);
            registry.Register(quality);
            Item item = new() { ItemId = 1, Code = new AssetLocation("test", "item") };
            store = new(registry, serializers, new ItemStack(item));
        }

        [TestCase(AttributeDisplayFormat.Number, 12.5f, 1, "12.5")]
        [TestCase(AttributeDisplayFormat.Percentage, 0.25f, 0, "25%")]
        [TestCase(AttributeDisplayFormat.SignedPercentage, 0.25f, 0, "+25%")]
        [TestCase(AttributeDisplayFormat.SignedPercentage, -0.25f, 0, "-25%")]
        [TestCase(AttributeDisplayFormat.Multiplier, 1.25f, 2, "×1.25")]
        [TestCase(AttributeDisplayFormat.RelativeMultiplier, 1.25f, 0, "+25%")]
        [TestCase(AttributeDisplayFormat.RelativeMultiplier, 0.75f, 0, "-25%")]
        [TestCase(AttributeDisplayFormat.Duration, 120f, 0, "2 min")]
        [TestCase(AttributeDisplayFormat.Duration, 7200f, 0, "2 h")]
        [TestCase(AttributeDisplayFormat.Duration, 15f, 0, "15 s")]
        [TestCase(AttributeDisplayFormat.Temperature, 250f, 0, "250°C")]
        public void NumericFormatting(AttributeDisplayFormat format, float value, int precision, string expected)
        {
            displays.Register(new(quality.Code, "test:quality-name") { Format = format, Precision = precision });
            store.Set(quality, value);
            Assert.Multiple(() =>
            {
                Assert.That(displays.GetLines(store).Single().Value, Is.EqualTo(expected));
                Assert.That(displays.GetText(false, store), Is.EqualTo("Quality: " + expected));
            });
        }

        [Test]
        public void AbsentAndDefaultValuesAreHiddenButModifiersAreShown()
        {
            displays.Register(new(quality.Code, "test:quality-name") { Format = AttributeDisplayFormat.RelativeMultiplier, Precision = 0 });
            Assert.That(displays.GetLines(store), Is.Empty);
            store.Set(quality, 1f);
            Assert.That(displays.GetLines(store), Is.Empty);
            store.Remove(quality.Code);
            store.SetModifier(quality, new("test:bonus", AttributeOperation.Multiply, 1.25f));
            Assert.That(displays.GetLines(store).Single().Value, Is.EqualTo("+25%"));
        }

        [Test]
        public void BaseValueCanBeDisplayedInsteadOfEffective()
        {
            displays.Register(new(quality.Code, "test:quality-name") { UseBaseValue = true, Precision = 1 });
            store.Set(quality, 1.5f);
            store.SetModifier(quality, new("test:bonus", AttributeOperation.Multiply, 2f));
            Assert.That(displays.GetLines(store).Single().Value, Is.EqualTo("1.5"));
        }

        [Test]
        public void HideAbsentCanBeDisabledIndependently()
        {
            displays.Register(new(quality.Code, "test:quality-name") { HideDefault = false });
            Assert.That(displays.GetLines(store), Is.Empty);
            store.Set(quality, 1f);
            Assert.That(displays.GetLines(store), Has.Count.EqualTo(1));
            AttributeDisplayService all = new(registry, _ => null);
            all.Register(new(quality.Code, "Quality") { HideDefault = false, HideAbsent = false });
            store.Remove(quality.Code);
            Assert.That(all.GetLines(store), Has.Count.EqualTo(1));
        }

        [Test]
        public void CategoriesLocalizationColorsDescriptionsAndOrdering()
        {
            AttributeDefinition<bool> seasoned = new("test:seasoned", false, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            registry.Register(seasoned);
            store.Set(seasoned, true);
            store.Set(quality, 1.5f);
            displays.Register(new(quality.Code, "test:quality-name")
            {
                Category = "test:category", Order = 20, Precision = 1, Description = "test:description",
                ColorRules = [new("#00FF00", Minimum: 1.25m)], Color = "#FFFFFF"
            });
            displays.Register(new(seasoned.Code, "Seasoned")
            {
                Category = "test:category", Order = 10, Format = AttributeDisplayFormat.Boolean,
                TrueText = "test:seasoned-name", ValueOnly = true
            });
            displays.Lock();
            Assert.That(displays.GetLines(store).Select(line => line.Attribute), Is.EqualTo(new[] { seasoned.Code, quality.Code }));
            string text = displays.GetText(true, store);
            Assert.That(text, Does.StartWith("<strong>Craftsmanship</strong>"));
            Assert.That(text, Does.Contain("Seasoned"));
            Assert.That(text, Does.Contain("Quality: <font color=\"#00FF00\">1.5</font>"));
            Assert.Multiple(() =>
            {
                Assert.That(text, Does.Contain("Improves longevity"));
                Assert.That(displays.GetText(false, store), Does.Not.Contain("Improves longevity"));
            });
            Assert.Throws<RegistryLockedException>(() => displays.Register(new("test:new", "New")));
        }

        [Test]
        public void VisibilityAndTargetRestriction()
        {
            store.Set(quality, 1.2f);
            displays.Register(new(quality.Code, "Quality") { MinimumVisible = 1.25m, Targets = AttributeTarget.ItemStack });
            Assert.That(displays.GetLines(store), Is.Empty);
            store.Set(quality, 1.3f);
            Assert.That(displays.GetLines(store), Has.Count.EqualTo(1));
            Block block = new() { Code = new AssetLocation("test", "brick") };
            BlockDefinitionDisplayStore blockStore = new(registry, serializers, block, null);
            Assert.That(displays.GetLines(blockStore), Is.Empty);
        }

        [Test]
        public void MarkupInStoredValuesAndNamesIsEscaped()
        {
            AttributeDefinition<string> text = new("test:text", "", AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            registry.Register(text);
            store.Set(text, "<a href='x'>Épée</a>\n×");
            displays.Register(new(text.Code, "<Name>") { Format = AttributeDisplayFormat.Text });
            string rendered = displays.GetText(false, store);
            Assert.That(rendered, Does.Contain("&lt;Name&gt;"));
            Assert.That(rendered, Does.Contain("&lt;a href='x'&gt;Épée&lt;/a&gt; ×"));
            Assert.That(rendered, Does.Not.Contain("<a"));
        }

        [Test]
        public void BrokenFormatterDoesNotBreakOtherDisplaysOrFloodLogs()
        {
            AttributeDefinition<bool> other = new("test:other", false, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            registry.Register(other);
            store.Set(other, true);
            store.Set(quality, 1.5f);
            displays.Register(new(quality.Code, "Quality") { Formatter = _ => throw new InvalidOperationException("broken") });
            displays.Register(new(other.Code, "Other") { Format = AttributeDisplayFormat.Boolean });
            Assert.That(displays.GetText(false, store), Is.EqualTo("Other: Yes"));
            Assert.Multiple(() =>
            {
                Assert.That(displays.GetText(false, store), Is.EqualTo("Other: Yes"));
                Assert.That(warnings, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void InvalidDisplayDoesNotDisableAttributeDefinition()
        {
            JsonAttributeDefinitionLoader loader = new(registry, new ModRequirementEvaluator(_ => false), displays);
            Assert.Multiple(() =>
            {
                Assert.That(loader.Load("""
            [{"code":"bad","type":"float","defaultValue":1,"targets":["ItemStack"],
              "display":{"name":"Bad","color":"red"}}]
            """, "test", warnings.Add), Is.EqualTo(1));
                Assert.That(registry.Contains("test:bad"), Is.True);
                Assert.That(displays.Definitions, Is.Empty);
                Assert.That(warnings, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void InlineAndExternalDisplaysLoadWithDependencies()
        {
            ModRequirementEvaluator mods = new(code => code == "installed");
            JsonAttributeDefinitionLoader loader = new(registry, mods, displays);
            Assert.That(loader.Load("""
            [{"code":"bonus","type":"float","defaultValue":1,"targets":["ItemStack"],"display":{
            "name":"Bonus","format":"relativeMultiplier","precision":0,"hideDefault":false,"hideAbsent":false}}]
            """, "test", warnings.Add), Is.EqualTo(1));
            JsonAttributeDisplayLoader external = new(displays, mods);
            Assert.Multiple(() =>
            {
                Assert.That(external.Load("""
            [{"attribute":"test:quality","name":"Quality","format":"multiplier","requiresMods":{"allOf":["installed"]}},
             {"attribute":"test:missing","name":"Missing","requiresMods":{"allOf":["missing"]}}]
            """, "anothermod", warnings.Add), Is.EqualTo(1));
                Assert.That(displays.Definitions, Has.Count.EqualTo(2));
                Assert.That(warnings, Is.Empty);
            });
        }

        [Test]
        public void ClientChunkSnapshotReadsInstanceAndDefaultsWithoutWriting()
        {
            IWorldChunk chunk = DispatchProxy.Create<IWorldChunk, WorldBlockStorageTests.TestChunk>();
            Block block = new()
            {
                Code = new AssetLocation("test", "brick"),
                Attributes = new JsonObject(new JObject { ["attributeslib"] = new JObject { [quality.Code] = 1.25f } })
            };
            BlockPos position = new(1, 2, 3, 0);
            ChunkAttributeStorage storage = new();
            BlockAttributeStore server = new(registry, serializers, storage, chunk,
                "0:1:2:3", block.Code.ToString(), () => block);
            ClientBlockDisplayStorage client = new();
            BlockDefinitionDisplayStore Read(Block target) => new(registry, serializers, target, client.Read(chunk, position, target));
            Assert.That(Read(block).Get(quality), Is.EqualTo(1.25f));
            server.Set(quality, 1.5f);
            BlockDefinitionDisplayStore snapshot = Read(block);
            Assert.That(snapshot.Get(quality), Is.EqualTo(1.5f));
            Assert.Throws<InvalidOperationException>(() => snapshot.Set(quality, 2f));
            Assert.Throws<InvalidOperationException>(() => snapshot.Remove(quality.Code));
            server.Set(quality, 1.75f);
            Assert.That(Read(block).Get(quality), Is.EqualTo(1.75f));
            Block different = new() { Code = new AssetLocation("test", "wood") };
            Assert.That(Read(different).Get(quality), Is.EqualTo(1f));
            server.Remove(quality.Code);
            Assert.Multiple(() =>
            {
                Assert.That(Read(block).Get(quality), Is.EqualTo(1.25f));
                Assert.That(((WorldBlockStorageTests.TestChunk)(object)chunk).Modified, Is.EqualTo(3));
            });
        }

        [Test]
        public void AppendPreservesVanillaTextWhenNothingIsDisplayed()
        {
            Assert.Multiple(() =>
            {
                Assert.That(DisplayHooks.Append("Vanilla\n", ""), Is.EqualTo("Vanilla\n"));
                Assert.That(DisplayHooks.Append("Vanilla\n", "Quality: 1.5"), Is.EqualTo("Vanilla\nQuality: 1.5"));
            });
        }
    }
}
