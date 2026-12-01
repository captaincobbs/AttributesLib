using System;

using AttributesLib.API;
using AttributesLib.Exceptions;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Serialization
{
    internal static class BuiltInSerializers
    {
        public static void Register(IAttributeSerializerRegistry registry)
        {
            Register<int, IntAttribute>(registry, value => new IntAttribute(value), attribute => attribute.value);
            Register<long, LongAttribute>(registry, value => new LongAttribute(value), attribute => attribute.value);
            Register<string, StringAttribute>(registry, value => new StringAttribute(value), attribute => attribute.value);
            Register<float, FloatAttribute>(registry, value => new FloatAttribute(value), attribute => attribute.value);
            Register<double, DoubleAttribute>(registry, value => new DoubleAttribute(value), attribute => attribute.value);
            Register<bool, BoolAttribute>(registry, value => new BoolAttribute(value), attribute => attribute.value);
        }

        private static void Register<T, TAttribute>(IAttributeSerializerRegistry registry, Func<T, TAttribute> serialize, Func<TAttribute, T> deserialize) where TAttribute : IAttribute
        {
            registry.Register(new AttributeSerializer<T>(value => serialize(value),
                attribute =>
                {
                    if (attribute is not TAttribute typed)
                    {
                        throw new AttributeFormatException($"Expected {typeof(TAttribute).Name}, found {attribute.GetType().Name}.");
                    }

                    return deserialize(typed);
                }));
        }
    }
}
