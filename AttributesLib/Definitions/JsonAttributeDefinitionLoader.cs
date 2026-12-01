using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;

using AttributesLib.API;
using AttributesLib.Requirements;
using AttributesLib.Presentation;
using AttributesLib.Stacking;
using AttributesLib.Transfers;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AttributesLib.Definitions
{
    internal sealed class JsonAttributeDefinitionLoader
    {
        private readonly IAttributeRegistry registry;
        private readonly ModRequirementEvaluator requirements;
        private readonly IAttributeDisplayService? displays;

        private static readonly HashSet<string> Fields = new(StringComparer.Ordinal)
        {
            "code", "type", "defaultValue", "targets", "transferPolicy", "minimum", "maximum", "requiresMods", "stackingPolicy", "transferPolicies", "display"
        };

        public JsonAttributeDefinitionLoader(IAttributeRegistry registry, ModRequirementEvaluator requirements, IAttributeDisplayService? displays = null)
        {
            this.registry = registry;
            this.requirements = requirements;
            this.displays = displays;
        }

        public int Load(string json, string domain, Action<string> warning)
        {
            JArray entries;
            try
            {
                using StringReader textReader = new(json);
                using JsonTextReader reader = new(textReader) { DateParseHandling = DateParseHandling.None };
                entries = JArray.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read())
                {
                    throw new JsonReaderException("Unexpected content after attribute definitions.");
                }
            }
            catch (JsonException exception)
            {
                warning(exception.Message);
                return 0;
            }

            int registered = 0;
            for (int index = 0; index < entries.Count; index++)
            {
                try
                {
                    if (Register(entries[index], domain, message => warning($"Entry {index}: {message}")))
                    {
                        registered++;
                    }
                }
                catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException or OverflowException or FormatException)
                {
                    warning($"Entry {index}: {exception.Message}");
                }
            }

            return registered;
        }

        private bool Register(JToken entry, string domain, Action<string> warning)
        {
            if (entry is not JObject definition)
            {
                throw new ArgumentException("Expected an attribute definition object.");
            }

            foreach (JProperty property in definition.Properties())
            {
                if (!Fields.Contains(property.Name))
                {
                    throw new ArgumentException($"Unknown field '{property.Name}'.");
                }
            }

            if (definition.TryGetValue("requiresMods", out JToken? dependency))
            {
                if (dependency is not JObject dependencyObject)
                {
                    throw new ArgumentException("requiresMods must be an object.");
                }

                foreach (JProperty property in dependencyObject.Properties())
                {
                    if (property.Name is not ("allOf" or "anyOf" or "noneOf") ||
                        property.Value is not JArray array)
                    {
                        throw new ArgumentException("Invalid mod requirement.");
                    }

                    foreach (JToken mod in array)
                    {
                        ReadString(mod);
                    }
                }

                if (!requirements.Matches(dependencyObject.ToObject<ModRequirement>()!))
                {
                    return false;
                }
            }

            string code = ReadString(definition["code"]);
            if (!code.Contains(':'))
            {
                code = domain + ":" + code;
            }

            if (!code.StartsWith(domain + ":", StringComparison.Ordinal) ||
                code.Length <= domain.Length + 1 || code.IndexOf(':', domain.Length + 1) >= 0)
            {
                throw new ArgumentException("Attribute code must belong to the asset's domain.");
            }

            foreach (char character in code)
            {
                if (char.IsWhiteSpace(character) || char.IsControl(character))
                {
                    throw new ArgumentException("Attribute code cannot contain whitespace or control characters.");
                }
            }

            if (registry.Contains(code))
            {
                throw new ArgumentException($"Attribute '{code}' is already registered.");
            }

            AttributeTarget targets = AttributeTarget.None;
            if (definition["targets"] is not JArray targetArray || targetArray.Count == 0)
            {
                throw new ArgumentException("targets must be a non-empty array.");
            }

            foreach (JToken target in targetArray)
            {
                AttributeTarget parsed = ReadEnum<AttributeTarget>(target);
                if (parsed == AttributeTarget.None)
                {
                    throw new ArgumentException("None is not a valid target.");
                }
                targets |= parsed;
            }

            AttributeTransferPolicy policy = definition["transferPolicy"] is JToken transfer ? ReadEnum<AttributeTransferPolicy>(transfer) : AttributeTransferPolicy.Discard;
            if (policy == AttributeTransferPolicy.Custom)
            {
                throw new ArgumentException("Custom transfer policies require C# registration.");
            }

            Dictionary<AttributeTransferKind, AttributeTransferPolicy> policies = [];
            if (definition["transferPolicies"] is JToken policyToken)
            {
                if (policyToken is not JObject policyObject)
                {
                    throw new ArgumentException("transferPolicies must be an object.");
                }

                foreach (JProperty property in policyObject.Properties())
                {
                    AttributeTransferKind kind = ReadEnum<AttributeTransferKind>(new JValue(property.Name));
                    AttributeTransferPolicy specific = ReadEnum<AttributeTransferPolicy>(property.Value);
                    if (specific == AttributeTransferPolicy.Custom || !policies.TryAdd(kind, specific))
                    {
                        throw new ArgumentException("Invalid or duplicate operation-specific policy.");
                    }
                }
            }

            AttributeStackingPolicy stacking = definition["stackingPolicy"] is JToken stackingToken ? ReadEnum<AttributeStackingPolicy>(stackingToken) : AttributeStackingPolicy.RequireEqual;
            if (stacking == AttributeStackingPolicy.Custom)
            {
                throw new ArgumentException("Custom stacking policies require C# registration.");
            }

            JToken value = definition["defaultValue"] ?? throw new ArgumentException("defaultValue is required.");
            switch (ReadString(definition["type"]))
            {
                case "int": RegisterNumber(definition, code, targets, policy, stacking, policies, value, ReadInteger<int>); break;
                case "long": RegisterNumber(definition, code, targets, policy, stacking, policies, value, ReadInteger<long>); break;
                case "float": RegisterNumber(definition, code, targets, policy, stacking, policies, value, ReadFloat); break;
                case "double": RegisterNumber(definition, code, targets, policy, stacking, policies, value, ReadDouble); break;
                case "bool":
                    ValidateNonNumeric(definition, policy);
                    foreach (AttributeTransferPolicy specific in policies.Values)
                    {
                        ValidateNonNumeric(definition, specific);
                    }
                    if (value.Type != JTokenType.Boolean)
                    {
                        throw new ArgumentException("Expected a boolean defaultValue.");
                    }
                    registry.Register(new AttributeDefinition<bool>(code, value.Value<bool>(), targets, policy, stackingPolicy: stacking, transferPolicies: policies));
                    break;
                case "string":
                    ValidateNonNumeric(definition, policy);
                    foreach (AttributeTransferPolicy specific in policies.Values)
                    {
                        ValidateNonNumeric(definition, specific);
                    }
                    if (value.Type != JTokenType.String)
                    {
                        throw new ArgumentException("Expected a string defaultValue.");
                    }
                    registry.Register(new AttributeDefinition<string>(code, value.Value<string>()!, targets, policy, stackingPolicy: stacking, transferPolicies: policies));
                    break;
                default: throw new ArgumentException("Unsupported attribute type.");
            }

            if (definition["display"] is JToken displayToken)
            {
                try
                {
                    AttributeDisplayDefinition display = JsonAttributeDisplayLoader.Parse(code, displayToken);
                    displays?.Register(display);
                }
                catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException or FormatException or OverflowException)
                {
                    // A cosmetic mistake must not disable a functional attribute.
                    warning($"Display for '{code}' ignored: {exception.Message}");
                }
            }

            return true;
        }

        private void RegisterNumber<T>(JObject definition, string code, AttributeTarget targets,
            AttributeTransferPolicy policy, AttributeStackingPolicy stacking, IReadOnlyDictionary<AttributeTransferKind, AttributeTransferPolicy> policies, JToken value, Func<JToken, T> read)
            where T : struct, INumber<T>
        {
            T? minimum = definition["minimum"] is JToken lower ? read(lower) : null;
            T? maximum = definition["maximum"] is JToken upper ? read(upper) : null;
            if (minimum.HasValue && maximum.HasValue && minimum.Value > maximum.Value)
            {
                throw new ArgumentException("minimum cannot exceed maximum.");
            }

            registry.Register(new AttributeDefinition<T>(code, read(value), targets, policy,candidate => T.IsFinite(candidate) && (!minimum.HasValue || candidate >= minimum.Value) && (!maximum.HasValue || candidate <= maximum.Value), stackingPolicy: stacking, transferPolicies: policies));
        }

        private static void ValidateNonNumeric(JObject definition, AttributeTransferPolicy policy)
        {
            if (definition.ContainsKey("minimum") || definition.ContainsKey("maximum") || policy is not (AttributeTransferPolicy.Copy or AttributeTransferPolicy.Discard))
            {
                throw new ArgumentException("Non-numeric attributes support Copy and Discard without numeric bounds.");
            }
        }

        private static T ReadInteger<T>(JToken token) where T : INumber<T>
        {
            if (token.Type != JTokenType.Integer)
            {
                throw new ArgumentException("Expected an integer.");
            }

            return T.Parse(((IFormattable)((JValue)token).Value!).ToString(null, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        private static double ReadDouble(JToken token)
        {
            if (token.Type is not (JTokenType.Integer or JTokenType.Float))
            {
                throw new ArgumentException("Expected a number.");
            }

            double value = double.Parse(((IFormattable)((JValue)token).Value!).ToString(null, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            if (!double.IsFinite(value))
            {
                throw new ArgumentException("Expected a finite number.");
            }

            return value;
        }

        private static float ReadFloat(JToken token)
        {
            float value = (float)ReadDouble(token);
            if (!float.IsFinite(value))
            {
                throw new ArgumentException("Number exceeds float range.");
            }

            return value;
        }

        private static string ReadString(JToken? token)
        {
            if (token?.Type != JTokenType.String || string.IsNullOrWhiteSpace(token.Value<string>()))
            {
                throw new ArgumentException("Expected a non-empty string.");
            }

            return token.Value<string>()!;
        }

        private static T ReadEnum<T>(JToken token) where T : struct, Enum
        {
            string name = ReadString(token);
            foreach (string candidate in Enum.GetNames<T>())
            {
                if (string.Equals(name, candidate, StringComparison.OrdinalIgnoreCase))
                {
                    return Enum.Parse<T>(candidate);
                }
            }

            throw new ArgumentException($"Unknown {typeof(T).Name} '{name}'.");
        }
    }
}