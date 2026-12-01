using System;
using System.Collections.Generic;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal static class NativeAttributePayload
    {
        internal static void Validate(IAttribute attribute)
        {
            Validate(attribute, new HashSet<IAttribute>(ReferenceEqualityComparer.Instance), 0);
            if (attribute is StringAttribute text && text.value is null)
            {
                throw new ArgumentException("Null string attribute.");
            }

            // Validate complex encodings before storing them, so a malformed custom serializer cannot introduce data which only fails later during a world save.
            if (attribute is not (IntAttribute or LongAttribute or FloatAttribute or DoubleAttribute or BoolAttribute or StringAttribute))
            {
                TreeAttribute wrapper = new();
                wrapper["value"] = attribute;
                AttributeTreePersistence.Decode(AttributeTreePersistence.Encode(wrapper));
            }
        }

        private static void Validate(IAttribute attribute, HashSet<IAttribute> ancestors, int depth)
        {
            ArgumentNullException.ThrowIfNull(attribute);
            Type type = attribute.GetType();
            if (depth > 64)
            {
                throw new ArgumentException("Attribute payload exceeds the supported tree depth.");
            }

            if (type == typeof(TreeAttribute))
            {
                if (!ancestors.Add(attribute))
                {
                    throw new ArgumentException("Attribute payload contains a cycle.");
                }

                foreach (KeyValuePair<string, IAttribute> entry in (TreeAttribute)attribute)
                {
                    Validate(entry.Value, ancestors, depth + 1);
                }

                ancestors.Remove(attribute);
                return;
            }

            if (type != typeof(IntAttribute) && type != typeof(LongAttribute) &&
                type != typeof(FloatAttribute) && type != typeof(DoubleAttribute) &&
                type != typeof(BoolAttribute) && type != typeof(StringAttribute) &&
                type != typeof(ByteArrayAttribute) && type != typeof(IntArrayAttribute) &&
                type != typeof(LongArrayAttribute) && type != typeof(FloatArrayAttribute) &&
                type != typeof(DoubleArrayAttribute) && type != typeof(BoolArrayAttribute) &&
                type != typeof(StringArrayAttribute))
            {
                throw new ArgumentException($"'{type.FullName}' is not a supported vanilla-only persistent attribute type. Encode custom values using vanilla trees or primitives.");
            }
        }
    }
}

