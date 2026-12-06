using System;
using System.Collections.Generic;
using System.IO;

using AttributesLib.API;
using AttributesLib.Requirements;

using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace AttributesLib.Interactions
{
    internal sealed class JsonAttributeInteractionLoader
    {
        private readonly IAttributeInteractionRegistry _registry;
        private readonly AttributeInteractionActionRegistry _actions;
        private readonly ModRequirementEvaluator _mods;
        private readonly JsonSerializer _serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            Converters = { new StringEnumConverter { AllowIntegerValues = false } }
        });

        private static readonly HashSet<string> _fields = new(StringComparer.Ordinal)
        {
            "code", "trigger", "action", "parameters", "priority", "requirements", "requiresMods"
        };

        public JsonAttributeInteractionLoader(IAttributeInteractionRegistry registry,
            AttributeInteractionActionRegistry actions, ModRequirementEvaluator mods)
        {
            this._registry = registry;
            this._actions = actions;
            this._mods = mods;
        }

        public int Load(string json, string domain, Action<string> warning)
        {
            JArray entries;
            try
            {
                using StringReader text = new(json);
                using JsonTextReader reader = new(text) { DateParseHandling = DateParseHandling.None };
                entries = JArray.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read())
                {
                    throw new JsonReaderException("Unexpected content after interaction definitions.");
                }
            }
            catch (JsonException exception)
            {
                warning(exception.Message);
                return 0;
            }

            int count = 0;
            for (int index = 0; index < entries.Count; index++)
            {
                try
                {
                    if (Register(entries[index], domain))
                    {
                        count++;
                    }
                }
                catch (Exception exception) when (exception is ArgumentException or JsonException or InvalidOperationException or FormatException or OverflowException or InvalidCastException)
                {
                    warning($"Entry {index}: {exception.Message}");
                }
            }

            return count;
        }

        private bool Register(JToken token, string domain)
        {
            if (token is not JObject entry)
            {
                throw new ArgumentException("Expected an interaction object.");
            }

            foreach (JProperty property in entry.Properties())
            {
                if (!_fields.Contains(property.Name))
                {
                    throw new ArgumentException($"Unknown field '{property.Name}'.");
                }
            }

            if (!_mods.MatchesCondition(entry["requiresMods"]))
            {
                return false;
            }

            string code = ReadCode(entry["code"], domain);
            if (!code.StartsWith(domain + ":", StringComparison.Ordinal))
            {
                throw new ArgumentException("Interaction code must belong to the asset domain.");
            }

            if (_registry.TryGet(code, out _))
            {
                throw new ArgumentException($"Duplicate interaction '{code}'.");
            }

            string trigger = ReadCode(entry["trigger"], domain);
            string action = ReadCode(entry["action"], domain);
            JObject parameters = entry["parameters"] is null ? [] : entry["parameters"] as JObject ?? throw new ArgumentException("parameters must be an object.");
            int priority = 0;
            if (entry["priority"] is JToken priorityToken && (priorityToken.Type != JTokenType.Integer || !int.TryParse(priorityToken.ToString(), out priority)))
            {
                throw new ArgumentException("priority must be an integer.");
            }

            AttributeRequirementGroup requirements = new();
            if (entry["requirements"] is JToken requirementToken)
            {
                if (requirementToken is not JObject requirementObject)
                {
                    throw new ArgumentException("requirements must be an object.");
                }

                ValidateRequirementShape(requirementObject);
                JObject attributeRules = (JObject)requirementObject.DeepClone();
                attributeRules.Remove("requiresMods");
                requirements = attributeRules.ToObject<AttributeRequirementGroup>(_serializer) ?? throw new ArgumentException("Invalid requirements.");
                if (requirementObject["requiresMods"] is { } modCondition)
                {
                    requirements = new AttributeRequirementGroup
                    {
                        AllOf = requirements.AllOf,
                        AnyOf = requirements.AnyOf,
                        NoneOf = requirements.NoneOf,
                        RequiresMods = ModRequirement.FromJson(modCondition)
                    };
                }
            }

            AttributeInteractionAction callbacks = _actions.Bind(action, parameters);
            _registry.Register(new AttributeInteractionDefinition(code, trigger, callbacks.Execute, requirements, callbacks.IsApplicable, priority));
            return true;
        }

        private void ValidateRequirementShape(JObject group)
        {
            foreach (JProperty property in group.Properties())
            {
                if (property.Name == "requiresMods")
                {
                    _mods.MatchesCondition(property.Value);
                    continue;
                }

                if (property.Name is not ("allOf" or "anyOf" or "noneOf") || property.Value is not JArray array)
                {
                    throw new ArgumentException("Invalid requirement group.");
                }

                foreach (JToken item in array)
                {
                    if (item is not JObject condition)
                    {
                        throw new ArgumentException("Expected a requirement object.");
                    }

                    foreach (JProperty field in condition.Properties())
                    {
                        switch (field.Name)
                        {
                            case "target":
                            case "attribute":
                            case "characterStat":
                            case "predicate":
                            case "comparison":
                                ReadString(field.Value);
                                break;
                            case "useBaseValue":
                                if (field.Value.Type != JTokenType.Boolean)
                                {
                                    throw new ArgumentException("useBaseValue must be boolean.");
                                }
                                break;
                            case "value":
                                break;
                            default:
                                throw new ArgumentException($"Unknown requirement field '{field.Name}'.");
                        }
                    }

                    int selectors = (condition["attribute"] is null ? 0 : 1) +
                        (condition["characterStat"] is null ? 0 : 1) + (condition["predicate"] is null ? 0 : 1);
                    if (selectors != 1)
                    {
                        throw new ArgumentException("Exactly one requirement selector is required.");
                    }
                }
            }
        }

        private static string ReadCode(JToken? token, string domain)
        {
            string code = ReadString(token);
            if (!code.Contains(':'))
            {
                code = domain + ":" + code;
            }

            int separator = code.IndexOf(':');
            if (separator <= 0 || separator == code.Length - 1 || code.IndexOf(':', separator + 1) >= 0)
            {
                throw new ArgumentException("Invalid namespaced identifier.");
            }

            foreach (char character in code)
            {
                if (char.IsWhiteSpace(character) || char.IsControl(character))
                {
                    throw new ArgumentException("Identifiers cannot contain whitespace.");
                }
            }

            return code;
        }

        private static string ReadString(JToken? token)
        {
            return token?.Type != JTokenType.String || string.IsNullOrWhiteSpace(token.Value<string>())
                ? throw new ArgumentException("Expected a non-empty string.")
                : token.Value<string>()!;
        }
    }
}

