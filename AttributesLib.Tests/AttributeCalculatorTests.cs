using AttributesLib.Definitions;
using AttributesLib.Modifiers;

namespace AttributesLib.Tests
{
    internal sealed class AttributeCalculatorTests
    {
        [Test]
        public void EmptyModifiersAreNeutral() => Assert.That(AttributeCalculator.CalculateNumeric(100f, []), Is.EqualTo(100f));

        [TestCase(AttributeOperation.Percent, 0.25f, 150f)]
        [TestCase(AttributeOperation.Multiply, 1.25f, 156.25f)]
        public void PercentageAndMultipliersStackDifferently(AttributeOperation operation, float operand, float expected)
        {
            AttributeModifier<float>[] modifiers = [new("test:first", operation, operand), new("test:second", operation, operand)];
            Assert.That(AttributeCalculator.CalculateNumeric(100f, modifiers), Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void ReplacementPriorityIsDeterministic()
        {
            AttributeModifier<int>[] modifiers = [new("test:a", AttributeOperation.Replace, 20, 2), new("test:z", AttributeOperation.Replace, 10, 1)];
            Assert.That(AttributeCalculator.CalculateNumeric(0, modifiers), Is.EqualTo(20));
        }
    }
}
