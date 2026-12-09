using AttributesLib.Requirements;

namespace AttributesLib.Tests
{
    internal sealed class ModRequirementTests
    {
        private readonly ModRequirementEvaluator _evaluator = new(code => code == "present");

        [Test]
        public void OmittedAnyOfAllowsOtherwiseSatisfiedRequirements() => Assert.That(_evaluator.Matches(new ModRequirement { AllOf = ["present"], NoneOf = ["absent"] }), Is.True);

        [Test]
        public void EmptyAnyOfNeverMatches() => Assert.That(_evaluator.Matches(new ModRequirement { AnyOf = [] }), Is.False);

        [Test]
        public void AllConditionsMustPass()
        {
            Assert.Multiple(() =>
            {
                Assert.That(_evaluator.Matches(new ModRequirement { AllOf = ["absent"], AnyOf = ["present"] }), Is.False);
                Assert.That(_evaluator.Matches(new ModRequirement { NoneOf = ["present"] }), Is.False);
                Assert.That(_evaluator.Matches(new ModRequirement { AnyOf = ["absent", "present"] }), Is.True);
            });
        }
    }
}
