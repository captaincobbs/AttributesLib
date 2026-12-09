using AttributesLib.Definitions;
using AttributesLib.Registry;
using AttributesLib.Requirements;
using AttributesLib.Serialization;
using AttributesLib.Storage;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class AttributeRequirementTests
    {
        private AttributeRegistry _registry = null!;
        private AttributeRequirementEvaluator _evaluator = null!;
        private ItemStackAttributeStore _store = null!;
        private AttributeRequirementContext _context = null!;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            AttributeSerializerRegistry serializers = new();
            BuiltInSerializers.Register(serializers);
            _evaluator = new(_registry, new ModRequirementEvaluator(code => code == "installed"));
            _store = new(_registry, serializers, new ItemStack { Attributes = new TreeAttribute() });
            _context = new AttributeRequirementContext().AddStore("heldItem", _store);
        }

        [Test]
        public void EffectiveAndBaseValuesAreDifferent()
        {
            AttributeDefinition<float> quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            _registry.Register(quality);
            _store.SetModifier(quality, new("test:bonus", AttributeOperation.Multiply, 1.5f));
            AttributeRequirement requirement = new() { Target = "heldItem", Attribute = quality.Code, Comparison = AttributeComparison.GreaterThanOrEqual, Value = new JValue(1.2) };
            Assert.Multiple(() =>
            {
                Assert.That(_evaluator.Matches(requirement, _context), Is.True);
                Assert.That(_evaluator.Matches(requirement with { UseBaseValue = true }, _context), Is.False);
            });
        }

        [Test]
        public void ExistenceDistinguishesDefaultFromStoredValue()
        {
            AttributeDefinition<bool> flag = new("test:flag", false, AttributeTarget.ItemStack, AttributeTransferPolicy.Discard);
            _registry.Register(flag);
            AttributeRequirement requirement = new() { Target = "heldItem", Attribute = flag.Code, Comparison = AttributeComparison.Exists };
            Assert.That(_evaluator.Matches(requirement, _context), Is.False);
            _store.Set(flag, false);
            Assert.Multiple(() =>
            {
                Assert.That(_evaluator.Matches(requirement, _context), Is.True);
                Assert.That(_evaluator.Matches(requirement with { Comparison = AttributeComparison.Equals, Value = new JValue(false) }, _context), Is.True);
            });
        }

        [Test]
        public void UnknownTargetsAndAttributesCannotPassByNegation()
        {
            AttributeRequirement unknown = new() { Target = "heldItem", Attribute = "test:unknown", Comparison = AttributeComparison.Exists };
            Assert.That(_evaluator.Matches(new AttributeRequirementGroup { NoneOf = [unknown] }, _context), Is.False);
            AttributeDefinition<bool> flag = new("test:flag", false, AttributeTarget.ItemStack, AttributeTransferPolicy.Discard);
            _registry.Register(flag);
            Assert.That(_evaluator.Matches(new AttributeRequirementGroup { NoneOf = [unknown with { Attribute = flag.Code, Target = "missing" }] }, _context), Is.False);
        }

        [Test]
        public void GroupsAndCustomPredicateCombineWithModDependencies()
        {
            _evaluator.RegisterPredicate("test:class", (_, value) => value?.Value<string>() == "butcher");
            AttributeRequirement condition = new() { Predicate = "test:class", Value = new JValue("butcher") };
            AttributeRequirementGroup group = new() { AllOf = [condition], AnyOf = [condition], NoneOf = [condition with { Value = new JValue("chef") }], RequiresMods = new ModRequirement { AllOf = ["installed"] } };
            Assert.Multiple(() =>
            {
                Assert.That(_evaluator.Matches(group, _context), Is.True);
                Assert.That(_evaluator.Matches(group with { AnyOf = [] }, _context), Is.False);
                Assert.That(_evaluator.Matches(group with { RequiresMods = new ModRequirement { AllOf = ["absent"] } }, _context), Is.False);
            });
        }

        [Test]
        public void WrongComparisonTypeFailsClosed()
        {
            AttributeDefinition<int> count = new("test:count", 5, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            _registry.Register(count);
            AttributeRequirement requirement = new() { Target = "heldItem", Attribute = count.Code, Comparison = AttributeComparison.NotEquals, Value = new JValue("5") };
            Assert.Multiple(() =>
            {
                Assert.That(_evaluator.Matches(requirement, _context), Is.False);
                Assert.That(_evaluator.Matches(new AttributeRequirementGroup { NoneOf = [requirement] }, _context), Is.False);
            });
        }

        [Test]
        public void JsonRequirementsCanBeDeserialized()
        {
            AttributeRequirementGroup group = JObject.Parse("""{"allOf":[{"target":"heldItem","attribute":"test:quality","comparison":"GreaterThanOrEqual","value":1.2}]}""").ToObject<AttributeRequirementGroup>()!;
            AttributeDefinition<float> quality = new("test:quality", 1.25f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            _registry.Register(quality);
            Assert.That(_evaluator.Matches(group, _context), Is.True);
        }
    }
}
