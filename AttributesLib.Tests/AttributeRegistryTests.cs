using AttributesLib.Definitions;
using AttributesLib.Exceptions;
using AttributesLib.Registry;

namespace AttributesLib.Tests
{
    internal sealed class AttributeRegistryTests
    {
        [Test]
        public void TypedLookupAndDuplicateRegistration()
        {
            AttributeRegistry registry = new();
            AttributeDefinition<int> definition = new("test:value", 1, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, null);
            registry.Register(definition);
            Assert.Multiple(() =>
            {
                Assert.That(registry.TryGet(definition.Code, out AttributeDefinition<int>? found), Is.True);
                Assert.That(found, Is.SameAs(definition));
                Assert.That(registry.TryGet<float>(definition.Code, out _), Is.False);
            });
            Assert.Throws<ArgumentException>(() => registry.Register(definition));
        }

        [Test]
        public void LockedRegistryRejectsRegistration()
        {
            AttributeRegistry registry = new();
            registry.Lock();
            registry.Lock();
            Assert.Throws<RegistryLockedException>(() => registry.Register(new AttributeDefinition<int>("test:value", 1, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy, null)));
        }
    }
}
