using AttributesLib.Definitions;

namespace AttributesLib.Tests
{
    internal sealed class AttributeDefinitionTests
    {
        [Test]
        public void DefaultMustPassValidator() => Assert.Throws<ArgumentException>(() => new AttributeDefinition<float>("test:quality", -1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, value => value >= 0));

        [TestCase(AttributeTarget.None)]
        [TestCase((AttributeTarget)128)]
        public void InvalidTargetsAreRejected(AttributeTarget target) => Assert.Throws<ArgumentOutOfRangeException>(() => new AttributeDefinition<int>("test:value", 1, target, AttributeTransferPolicy.Copy, null));

        [Test]
        public void ValidatorIsOptionalAndRejectsWrongType()
        {
            AttributeDefinition<int> definition = new("test:value", 1, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, null);
            Assert.Multiple(() =>
            {
                Assert.That(definition.IsValid(2), Is.True);
                Assert.That(definition.IsValid("2"), Is.False);
            });
        }
    }
}
