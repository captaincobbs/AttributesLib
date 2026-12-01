using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using AttributesLib.API;
using AttributesLib.Definitions;

using Newtonsoft.Json.Linq;

namespace AttributesLib.Diagnostics
{
    internal interface IAttributeDiagnostics
    {
        bool TryGetStoredValue(IAttributeStore store, out object? value);
        IEnumerable<string> DescribeModifiers(IAttributeModifierStore store);
        void SetFromJson(IAttributeStore store, JToken token);
    }

    internal static class DiagnosticValue
    {
        internal static string Format(object? value)
        {
            return (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "(null)")
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;");
        }

        internal static T Parse<T>(JToken token)
        {
            Type type = typeof(T);
            bool valid = Type.GetTypeCode(type) switch
            {
                TypeCode.Boolean => token.Type == JTokenType.Boolean,
                TypeCode.String => token.Type == JTokenType.String,
                TypeCode.Int32 or TypeCode.Int64 => token.Type == JTokenType.Integer,
                TypeCode.Single or TypeCode.Double or TypeCode.Decimal => token.Type is JTokenType.Integer or JTokenType.Float,
                _ => false
            };
            if (!valid || type.IsEnum)
            {
                throw new ArgumentException($"Expected a supported JSON value for {type.Name}.");
            }

            T value = token.ToObject<T>()!;
            if (value is float single && !float.IsFinite(single) || value is double floating && !double.IsFinite(floating))
            {
                throw new ArgumentException("Expected a finite number.");
            }

            return value;
        }

        internal static IEnumerable<string> DescribeModifiers<T>(AttributeDefinition<T> definition, IAttributeModifierStore store)
        {
            return store.GetModifiers(definition).OrderBy(modifier => modifier.Priority)
                .ThenBy(modifier => modifier.Source, StringComparer.Ordinal)
                .Select(modifier => $"{Format(modifier.Source)} {modifier.Operation} {Format(modifier.Value)} (priority {modifier.Priority})");
        }
    }
}
