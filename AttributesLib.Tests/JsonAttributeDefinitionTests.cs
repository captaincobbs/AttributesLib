using AttributesLib.Definitions;
using AttributesLib.Registry;
using AttributesLib.Requirements;

namespace AttributesLib.Tests
{
    internal sealed class JsonAttributeDefinitionTests
    {
        private AttributeRegistry _registry = null!;
        private JsonAttributeDefinitionLoader _loader = null!;
        private List<string> _warnings = null!;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _loader = new(_registry, new ModRequirementEvaluator(code => code == "installed"));
            _warnings = [];
        }

        [Test]
        public void RegistersTypedDefinitionWithBounds()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Load("""
            [{"code":"quality","type":"float","defaultValue":1.0,"minimum":0,"maximum":2,
              "targets":["ItemStack","BlockEntity"],"transferPolicy":"WeightedAverage"}]
            """), Is.EqualTo(1));
                Assert.That(_registry.TryGet("test:quality", out AttributeDefinition<float>? definition), Is.True);
                Assert.That(definition!.Targets, Is.EqualTo(AttributeTarget.ItemStack | AttributeTarget.BlockEntity));
                Assert.That(definition.TransferPolicy, Is.EqualTo(AttributeTransferPolicy.WeightedAverage));
                Assert.That(definition.IsValid(2f), Is.True);
                Assert.That(definition.IsValid(2.1f), Is.False);
                Assert.That(definition.IsValid(float.NaN), Is.False);
                Assert.That(_warnings, Is.Empty);
            });
        }

        [Test]
        public void SupportsBuiltInSerializableTypes()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Load("""
            [
              {"code":"i","type":"int","defaultValue":3,"targets":["Entity"]},
              {"code":"l","type":"long","defaultValue":9223372036854775807,"targets":["Entity"]},
              {"code":"d","type":"double","defaultValue":1.5,"targets":["Entity"]},
              {"code":"b","type":"bool","defaultValue":true,"targets":["Entity"]},
              {"code":"s","type":"string","defaultValue":"2026-01-01T00:00:00Z","targets":["Entity"]}
            ]
            """), Is.EqualTo(5));
                Assert.That(_registry.TryGet<int>("test:i", out _), Is.True);
                Assert.That(_registry.TryGet("test:l", out AttributeDefinition<long>? large), Is.True);
                Assert.That(large!.DefaultValue, Is.EqualTo(long.MaxValue));
                Assert.That(_registry.TryGet<double>("test:d", out _), Is.True);
                Assert.That(_registry.TryGet<bool>("test:b", out _), Is.True);
                Assert.That(_registry.TryGet("test:s", out AttributeDefinition<string>? label), Is.True);
                Assert.That(label!.DefaultValue, Is.EqualTo("2026-01-01T00:00:00Z"));
            });
        }

        [Test]
        public void DependenciesCanIncludeAndExcludeDefinitions()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Load("""
            [
              {"code":"a","type":"int","defaultValue":3,"targets":["Entity"],"requiresMods":{"allOf":["installed"]}},
              {"code":"b","type":"int","defaultValue":3,"targets":["Entity"],"requiresMods":{"noneOf":["installed"]}},
              {"code":"c","type":"int","defaultValue":3,"targets":["Entity"],"requiresMods":{"noneOf":["absent"]}}
            ]
            """), Is.EqualTo(2));
                Assert.That(_registry.Contains("test:a"), Is.True);
                Assert.That(_registry.Contains("test:b"), Is.False);
                Assert.That(_registry.Contains("test:c"), Is.True);
                Assert.That(_warnings, Is.Empty);
            });
        }

        [Test]
        public void BadEntriesCannotPreventValidSiblingsFromRegistering()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Load("""
            [
              {"code":"bad","type":"int","defaultValue":9223372036854775808,"targets":["Entity"]},
              {"code":"bad","type":"float","defaultValue":3,"maximum":2,"targets":["Entity"]},
              {"code":"bad","type":"int","defaultValue":2.5,"targets":["Entity"]},
              {"code":"bad","type":"bool","defaultValue":"true","targets":["Entity"]},
              {"code":"bad","type":"string","defaultValue":"a","targets":["Entity"],"transferPolicy":"Sum"},
              {"code":"bad","type":"int","defaultValue":3,"targets":["Entity"],"transferPolicy":"Custom"},
              {"code":"bad","type":"int","defaultValue":3,"targets":["None","Entity"]},
              {"code":"bad","type":"int","defaultValue":3,"targets":["Entity"],"requiresMods":{"allOf":null}},
              {"code":"other:bad","type":"int","defaultValue":3,"targets":["Entity"]},
              {"code":"good","type":"int","defaultValue":3,"targets":["Entity"]}
            ]
            """), Is.EqualTo(1));
                Assert.That(_warnings, Has.Count.EqualTo(9));
                Assert.That(_registry.Contains("test:good"), Is.True);
            });
        }

        [Test]
        public void DuplicateDefinitionsDoNotOverwriteExistingValues()
        {
            const string json = """[{"code":"x","type":"int","defaultValue":1,"targets":["Entity"]}]""";
            Assert.Multiple(() =>
            {
                Assert.That(Load(json), Is.EqualTo(1));
                Assert.That(Load(json.Replace(":1", ":2")), Is.Zero);
                Assert.That(_registry.TryGet("test:x", out AttributeDefinition<int>? definition), Is.True);
                Assert.That(definition!.DefaultValue, Is.EqualTo(1));
                Assert.That(_warnings, Has.Count.EqualTo(1));
            });
        }

        [TestCase("[")]
        [TestCase("{}")]
        [TestCase("[] []")]
        [TestCase("[{\"code\":\"a\",\"code\":\"b\"}]")]
        public void InvalidDocumentsAreRejected(string json)
        {
            Assert.Multiple(() =>
            {
                Assert.That(Load(json), Is.Zero);
                Assert.That(_warnings, Has.Count.EqualTo(1));
                Assert.That(_registry.Definitions, Is.Empty);
            });
        }

        private int Load(string json) => _loader.Load(json, "test", _warnings.Add);
    }
}
