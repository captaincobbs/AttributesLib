using AttributesLib.Exceptions;
using AttributesLib.Registry;
using AttributesLib.Serialization;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class AttributeSerializerTests
    {
        [TestCase(12)]
        [TestCase(12L)]
        [TestCase(1.25f)]
        [TestCase(1.25d)]
        [TestCase(true)]
        [TestCase("prepared")]
        public void BuiltInTypesRoundTrip(object value)
        {
            AttributeSerializerRegistry registry = new();
            BuiltInSerializers.Register(registry);
            IAttributeSerializer serializer = registry.Get(value.GetType());
            Assert.That(serializer.Deserialize(serializer.Serialize(value)), Is.EqualTo(value));
        }

        [Test]
        public void IncorrectNativeTypeHasExplicitFormatError()
        {
            AttributeSerializerRegistry registry = new();
            BuiltInSerializers.Register(registry);
            Assert.Throws<AttributeFormatException>(() => registry.Get<float>().Deserialize(new IntAttribute(1)));
        }
    }
}
