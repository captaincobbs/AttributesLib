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
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;
        private AttributeDisplayService _displays = null!;
        private ItemStackAttributeStore _store = null!;
        private AttributeDefinition<float> _quality = null!;
        private List<string> _warnings = null!;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _serializers = new();
            BuiltInSerializers.Register(_serializers);
            _warnings = [];
            _displays = new(_registry, key => key switch
            {
                "test:quality-name" => "Quality",
                "test:category" => "Craftsmanship",
                "test:description" => "Improves longevity",
                "test:seasoned-name" => "Seasoned",
                _ => null
            }, _warnings.Add);
            _quality = new("test:quality", 1f, AttributeTarget.ItemStack | AttributeTarget.Block, AttributeTransferPolicy.Copy);
            _registry.Register(_quality);
            Item item = new() { ItemId = 1, Code = new AssetLocation("test", "item") };
            _store = new(_registry, _serializers, new ItemStack(item));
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
            _displays.Register(new(_quality.Code, "test:quality-name") { Format = format, Precision = precision });
            _store.Set(_quality, value);
            Assert.Multiple(() =>
            {
                Assert.That(_displays.GetLines(_store).Single().Value, Is.EqualTo(expected));
                Assert.That(_displays.GetText(false, _store), Is.EqualTo("Quality: " + expected));
            });
        }

        [Test]
        public void AbsentAndDefaultValuesAreHiddenButModifiersAreShown()
        {
            _displays.Register(new(_quality.Code, "test:quality-name") { Format = AttributeDisplayFormat.RelativeMultiplier, Precision = 0 });
            Assert.That(_displays.GetLines(_store), Is.Empty);
            _store.Set(_quality, 1f);
            Assert.That(_displays.GetLines(_store), Is.Empty);
            _store.Remove(_quality.Code);
            _store.SetModifier(_quality, new("test:bonus", AttributeOperation.Multiply, 1.25f));
            Assert.That(_displays.GetLines(_store).Single().Value, Is.EqualTo("+25%"));
        }

        [Test]
        public void BaseValueCanBeDisplayedInsteadOfEffective()
        {
            _displays.Register(new(_quality.Code, "test:quality-name") { UseBaseValue = true, Precision = 1 });
            _store.Set(_quality, 1.5f);
            _store.SetModifier(_quality, new("test:bonus", AttributeOperation.Multiply, 2f));
            Assert.That(_displays.GetLines(_store).Single().Value, Is.EqualTo("1.5"));
        }

        [Test]
        public void HideAbsentCanBeDisabledIndependently()
        {
            _displays.Register(new(_quality.Code, "test:quality-name") { HideDefault = false });
            Assert.That(_displays.GetLines(_store), Is.Empty);
            _store.Set(_quality, 1f);
            Assert.That(_displays.GetLines(_store), Has.Count.EqualTo(1));
            AttributeDisplayService all = new(_registry, _ => null);
            all.Register(new(_quality.Code, "Quality") { HideDefault = false, HideAbsent = false });
            _store.Remove(_quality.Code);
            Assert.That(all.GetLines(_store), Has.Count.EqualTo(1));
        }

        [Test]
        public void CategoriesLocalizationColorsDescriptionsAndOrdering()
        {
            AttributeDefinition<bool> seasoned = new("test:seasoned", false, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            _registry.Register(seasoned);
            _store.Set(seasoned, true);
            _store.Set(_quality, 1.5f);
            _displays.Register(new(_quality.Code, "test:quality-name")
            {
                Category = "test:category",
                Order = 20,
                Precision = 1,
                Description = "test:description",
                ColorRules = [new("#00FF00", Minimum: 1.25m)],
                Color = "#FFFFFF"
            });
            _displays.Register(new(seasoned.Code, "Seasoned")
            {
                Category = "test:category",
                Order = 10,
                Format = AttributeDisplayFormat.Boolean,
                TrueText = "test:seasoned-name",
                ValueOnly = true
            });
            _displays.Lock();
            Assert.That(_displays.GetLines(_store).Select(line => line.Attribute), Is.EqualTo(new[] { seasoned.Code, _quality.Code }));
            string text = _displays.GetText(true, _store);
            Assert.That(text, Does.StartWith("<strong>Craftsmanship</strong>"));
            Assert.That(text, Does.Contain("Seasoned"));
            Assert.That(text, Does.Contain("Quality: <font color=\"#00FF00\">1.5</font>"));
            Assert.Multiple(() =>
            {
                Assert.That(text, Does.Contain("Improves longevity"));
                Assert.That(_displays.GetText(false, _store), Does.Not.Contain("Improves longevity"));
            });
            Assert.Throws<RegistryLockedException>(() => _displays.Register(new("test:new", "New")));
        }

        [Test]
        public void VisibilityAndTargetRestriction()
        {
            _store.Set(_quality, 1.2f);
            _displays.Register(new(_quality.Code, "Quality") { MinimumVisible = 1.25m, Targets = AttributeTarget.ItemStack });
            Assert.That(_displays.GetLines(_store), Is.Empty);
            _store.Set(_quality, 1.3f);
            Assert.That(_displays.GetLines(_store), Has.Count.EqualTo(1));
            Block block = new() { Code = new AssetLocation("test", "brick") };
            BlockDefinitionDisplayStore blockStore = new(_registry, _serializers, block, null);
            Assert.That(_displays.GetLines(blockStore), Is.Empty);
        }

        [Test]
        public void MarkupInStoredValuesAndNamesIsEscaped()
        {
            AttributeDefinition<string> text = new("test:text", "", AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            _registry.Register(text);
            _store.Set(text, "<a href='x'>Épée</a>\n×");
            _displays.Register(new(text.Code, "<Name>") { Format = AttributeDisplayFormat.Text });
            string rendered = _displays.GetText(false, _store);
            Assert.That(rendered, Does.Contain("&lt;Name&gt;"));
            Assert.That(rendered, Does.Contain("&lt;a href='x'&gt;Épée&lt;/a&gt; ×"));
            Assert.That(rendered, Does.Not.Contain("<a"));
        }

        [Test]
        public void BrokenFormatterDoesNotBreakOtherDisplaysOrFloodLogs()
        {
            AttributeDefinition<bool> other = new("test:other", false, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            _registry.Register(other);
            _store.Set(other, true);
            _store.Set(_quality, 1.5f);
            _displays.Register(new(_quality.Code, "Quality") { Formatter = _ => throw new InvalidOperationException("broken") });
            _displays.Register(new(other.Code, "Other") { Format = AttributeDisplayFormat.Boolean });
            Assert.That(_displays.GetText(false, _store), Is.EqualTo("Other: Yes"));
            Assert.Multiple(() =>
            {
                Assert.That(_displays.GetText(false, _store), Is.EqualTo("Other: Yes"));
                Assert.That(_warnings, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void InvalidDisplayDoesNotDisableAttributeDefinition()
        {
            JsonAttributeDefinitionLoader loader = new(_registry, new ModRequirementEvaluator(_ => false), _displays);
            Assert.Multiple(() =>
            {
                Assert.That(loader.Load("""
            [{"code":"bad","type":"float","defaultValue":1,"targets":["ItemStack"],
              "display":{"name":"Bad","color":"red"}}]
            """, "test", _warnings.Add), Is.EqualTo(1));
                Assert.That(_registry.Contains("test:bad"), Is.True);
                Assert.That(_displays.Definitions, Is.Empty);
                Assert.That(_warnings, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void InlineAndExternalDisplaysLoadWithDependencies()
        {
            ModRequirementEvaluator mods = new(code => code == "installed");
            JsonAttributeDefinitionLoader loader = new(_registry, mods, _displays);
            Assert.That(loader.Load("""
            [{"code":"bonus","type":"float","defaultValue":1,"targets":["ItemStack"],"display":{
            "name":"Bonus","format":"relativeMultiplier","precision":0,"hideDefault":false,"hideAbsent":false}}]
            """, "test", _warnings.Add), Is.EqualTo(1));
            JsonAttributeDisplayLoader external = new(_displays, mods);
            Assert.Multiple(() =>
            {
                Assert.That(external.Load("""
            [{"attribute":"test:quality","name":"Quality","format":"multiplier","requiresMods":{"allOf":["installed"]}},
             {"attribute":"test:missing","name":"Missing","requiresMods":{"allOf":["missing"]}}]
            """, "anothermod", _warnings.Add), Is.EqualTo(1));
                Assert.That(_displays.Definitions, Has.Count.EqualTo(2));
                Assert.That(_warnings, Is.Empty);
            });
        }

        [Test]
        public void ClientChunkSnapshotReadsInstanceAndDefaultsWithoutWriting()
        {
            IWorldChunk chunk = DispatchProxy.Create<IWorldChunk, WorldBlockStorageTests.TestChunk>();
            Block block = new()
            {
                Code = new AssetLocation("test", "brick"),
                Attributes = new JsonObject(new JObject { ["attributeslib"] = new JObject { [_quality.Code] = 1.25f } })
            };
            BlockPos position = new(1, 2, 3, 0);
            ChunkAttributeStorage storage = new();
            BlockAttributeStore server = new(_registry, _serializers, storage, chunk,
                "0:1:2:3", block.Code.ToString(), () => block);
            ClientBlockDisplayStorage client = new();
            BlockDefinitionDisplayStore Read(Block target) => new(_registry, _serializers, target, client.Read(chunk, position, target));
            Assert.That(Read(block).Get(_quality), Is.EqualTo(1.25f));
            server.Set(_quality, 1.5f);
            BlockDefinitionDisplayStore snapshot = Read(block);
            Assert.That(snapshot.Get(_quality), Is.EqualTo(1.5f));
            Assert.Throws<InvalidOperationException>(() => snapshot.Set(_quality, 2f));
            Assert.Throws<InvalidOperationException>(() => snapshot.Remove(_quality.Code));
            server.Set(_quality, 1.75f);
            Assert.That(Read(block).Get(_quality), Is.EqualTo(1.75f));
            Block different = new() { Code = new AssetLocation("test", "wood") };
            Assert.That(Read(different).Get(_quality), Is.EqualTo(1f));
            server.Remove(_quality.Code);
            Assert.Multiple(() =>
            {
                Assert.That(Read(block).Get(_quality), Is.EqualTo(1.25f));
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
