using AttributesLib.Diagnostics;
using AttributesLib.Registry;
using AttributesLib.Requirements;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;

namespace AttributesLib.Tests
{
    internal sealed class BuiltInRequirementPredicateTests
    {
        private readonly AttributeRequirementEvaluator _evaluator = new(new AttributeRegistry(), new ModRequirementEvaluator(_ => false));

        [TestCase("game:grain-*", true)]
        [TestCase("other:grain-*", false)]
        [TestCase("game:grain-r?e", true)]
        [TestCase("grain-*", false)]
        public void ItemCodeMatchesDomainAndWildcard(string pattern, bool expected)
        {
            Item item = new() { ItemId = 1, Code = new AssetLocation("game", "grain-rye") };
            AttributeRequirementContext context = new() { HeldItem = new DummySlot(new ItemStack(item, 3)) };
            Assert.That(_evaluator.Matches(new AttributeRequirement
            {
                Target = "heldItem",
                Predicate = "attributeslib:item-code",
                Value = new JValue(pattern)
            }, context), Is.EqualTo(expected));
        }

        [Test]
        public void EmptySlotDiffersFromMissingSlotUnderNegation()
        {
            AttributeRequirement requirement = new()
            {
                Target = "targetItem",
                Predicate = "attributeslib:item-empty",
                Value = new JValue(false)
            };
            AttributeRequirementGroup group = new() { NoneOf = [requirement] };
            Assert.Multiple(() =>
            {
                Assert.That(_evaluator.Matches(group, new AttributeRequirementContext()), Is.False);
                Assert.That(_evaluator.Matches(group, new AttributeRequirementContext { TargetItem = new DummySlot() }), Is.True);
            });
        }

        [Test]
        public void QuantityUsesNumericComparison()
        {
            Item item = new() { ItemId = 1, Code = new AssetLocation("test", "grain") };
            AttributeRequirementContext context = new() { HeldItem = new DummySlot(new ItemStack(item, 3)) };
            AttributeRequirement requirement = new()
            {
                Target = "heldItem",
                Predicate = "attributeslib:item-quantity",
                Comparison = AttributeComparison.GreaterThanOrEqual,
                Value = new JValue(3)
            };
            Assert.Multiple(() =>
            {
                Assert.That(_evaluator.Matches(requirement, context), Is.True);
                Assert.That(_evaluator.Matches(requirement with { Value = new JValue("3") }, context), Is.False);
            });
        }

        [Test]
        public void ReservedCodesCannotBeOverridden() => Assert.Throws<InvalidOperationException>(() => _evaluator.RegisterPredicate("attributeslib:block-code", (_, _) => true));

        [Test]
        public void DiagnosticValuesRejectLossyConversions()
        {
            Assert.That(DiagnosticValue.Parse<long>(JToken.Parse("9007199254740993")), Is.EqualTo(9007199254740993L));
            Assert.Throws<ArgumentException>(() => DiagnosticValue.Parse<int>(JToken.Parse("1.5")));
            Assert.Throws<ArgumentException>(() => DiagnosticValue.Parse<bool>(new JValue("true")));
            Assert.Throws<ArgumentException>(() => DiagnosticValue.Parse<float>(new JValue(double.PositiveInfinity)));
        }
    }
}
