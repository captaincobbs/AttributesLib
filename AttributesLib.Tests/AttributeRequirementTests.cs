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
        private AttributeRegistry registry = null!;
        private AttributeRequirementEvaluator evaluator = null!;
        private ItemStackAttributeStore store = null!;
        private AttributeRequirementContext context = null!;

        [SetUp]
        public void Setup()
        {
            registry = new();
            AttributeSerializerRegistry serializers = new();
            BuiltInSerializers.Register(serializers);
            evaluator = new(registry, new ModRequirementEvaluator(code => code == "installed"));
            store = new(registry, serializers, new ItemStack { Attributes = new TreeAttribute() });
            context = new AttributeRequirementContext().AddStore("heldItem", store);
        }

        [Test]
        public void EffectiveAndBaseValuesAreDifferent()
        {
            AttributeDefinition<float> quality = new("test:quality", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            registry.Register(quality);
            store.SetModifier(quality, new("test:bonus", AttributeOperation.Multiply, 1.5f));
            AttributeRequirement requirement = new() { Target = "heldItem", Attribute = quality.Code, Comparison = AttributeComparison.GreaterThanOrEqual, Value = new JValue(1.2) };
            Assert.Multiple(() =>
            {
                Assert.That(evaluator.Matches(requirement, context), Is.True);
                Assert.That(evaluator.Matches(requirement with { UseBaseValue = true }, context), Is.False);
            });
        }

        [Test]
        public void ExistenceDistinguishesDefaultFromStoredValue()
        {
            AttributeDefinition<bool> flag = new("test:flag", false, AttributeTarget.ItemStack, AttributeTransferPolicy.Discard);
            registry.Register(flag);
            AttributeRequirement requirement = new() { Target = "heldItem", Attribute = flag.Code, Comparison = AttributeComparison.Exists };
            Assert.That(evaluator.Matches(requirement, context), Is.False);
            store.Set(flag, false);
            Assert.Multiple(() =>
            {
                Assert.That(evaluator.Matches(requirement, context), Is.True);
                Assert.That(evaluator.Matches(requirement with { Comparison = AttributeComparison.Equals, Value = new JValue(false) }, context), Is.True);
            });
        }

        [Test]
        public void UnknownTargetsAndAttributesCannotPassByNegation()
        {
            AttributeRequirement unknown = new() { Target = "heldItem", Attribute = "test:unknown", Comparison = AttributeComparison.Exists };
            Assert.That(evaluator.Matches(new AttributeRequirementGroup { NoneOf = [unknown] }, context), Is.False);
            AttributeDefinition<bool> flag = new("test:flag", false, AttributeTarget.ItemStack, AttributeTransferPolicy.Discard);
            registry.Register(flag);
            Assert.That(evaluator.Matches(new AttributeRequirementGroup { NoneOf = [unknown with { Attribute = flag.Code, Target = "missing" }] }, context), Is.False);
        }

        [Test]
        public void GroupsAndCustomPredicateCombineWithModDependencies()
        {
            evaluator.RegisterPredicate("test:class", (_, value) => value?.Value<string>() == "butcher");
            AttributeRequirement condition = new() { Predicate = "test:class", Value = new JValue("butcher") };
            AttributeRequirementGroup group = new() { AllOf = [condition], AnyOf = [condition], NoneOf = [condition with { Value = new JValue("chef") }], RequiresMods = new ModRequirement { AllOf = ["installed"] } };
            Assert.Multiple(() =>
            {
                Assert.That(evaluator.Matches(group, context), Is.True);
                Assert.That(evaluator.Matches(group with { AnyOf = [] }, context), Is.False);
                Assert.That(evaluator.Matches(group with { RequiresMods = new ModRequirement { AllOf = ["absent"] } }, context), Is.False);
            });
        }

        [Test]
        public void WrongComparisonTypeFailsClosed()
        {
            AttributeDefinition<int> count = new("test:count", 5, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            registry.Register(count);
            AttributeRequirement requirement = new() { Target = "heldItem", Attribute = count.Code, Comparison = AttributeComparison.NotEquals, Value = new JValue("5") };
            Assert.Multiple(() =>
            {
                Assert.That(evaluator.Matches(requirement, context), Is.False);
                Assert.That(evaluator.Matches(new AttributeRequirementGroup { NoneOf = [requirement] }, context), Is.False);
            });
        }

        [Test]
        public void JsonRequirementsCanBeDeserialized()
        {
            AttributeRequirementGroup group = JObject.Parse("""{"allOf":[{"target":"heldItem","attribute":"test:quality","comparison":"GreaterThanOrEqual","value":1.2}]}""").ToObject<AttributeRequirementGroup>()!;
            AttributeDefinition<float> quality = new("test:quality", 1.25f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy);
            registry.Register(quality);
            Assert.That(evaluator.Matches(group, context), Is.True);
        }
    }
}
