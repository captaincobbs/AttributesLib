using System;
using System.Globalization;

using AttributesLib.Definitions;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    public static class JsonAttributeDefaults
    {
        /// <summary>Read a typed intrinsic value from a content definition, without accessing persisted data.</summary>
        public static bool TryRead<T>(JsonObject? attributes, AttributeDefinition<T> definition, out T value)
        {
            ArgumentNullException.ThrowIfNull(definition);
            value = definition.DefaultValue;
            if (attributes?.Token is not JObject properties || properties["attributeslib"] is not JObject defaults || defaults[definition.Code] is not JValue token || token.Value is null)
            {
                return false;
            }

            object? candidate = null;
            if (typeof(T) == typeof(string) && token.Type == JTokenType.String)
            {
                candidate = token.Value;
            }
            else if (typeof(T) == typeof(bool) && token.Type == JTokenType.Boolean)
            {
                candidate = token.Value;
            }
            else if (token.Type is JTokenType.Integer or JTokenType.Float && token.Value is IFormattable number)
            {
                string text = number.ToString(null, CultureInfo.InvariantCulture);
                if (typeof(T) == typeof(int) && token.Type == JTokenType.Integer && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer))
                {
                    candidate = integer;
                }
                else if (typeof(T) == typeof(long) && token.Type == JTokenType.Integer && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long large))
                {
                    candidate = large;
                }
                else if (typeof(T) == typeof(float) && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float single) && float.IsFinite(single))
                {
                    candidate = single;
                }
                else if (typeof(T) == typeof(double) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double floating) && double.IsFinite(floating))
                {
                    candidate = floating;
                }
            }

            if (candidate is T typed && definition.IsValid(typed))
            {
                value = typed;
                return true;
            }

            return false;
        }
    }
}

