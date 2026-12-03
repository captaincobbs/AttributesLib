using System;
using System.Collections.Generic;
using System.IO;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Requirements;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AttributesLib.Presentation
{
    internal sealed class JsonAttributeDisplayLoader(IAttributeDisplayService displays, ModRequirementEvaluator requirements)
    {
        internal int Load(string json, string domain, Action<string> warning)
        {
            JArray entries;
            try
            {
                using StringReader source = new(json);
                using JsonTextReader reader = new(source) { DateParseHandling = DateParseHandling.None };
                entries = JArray.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read())
                {
                    throw new JsonReaderException("Unexpected content after display definitions.");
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
                    if (entries[index] is not JObject entry)
                    {
                        throw new ArgumentException("Expected display definition object.");
                    }

                    JObject options = (JObject)entry.DeepClone();
                    string code = String(options, "attribute") ?? throw new ArgumentException("attribute is required.");
                    options.Remove("attribute");
                    if (!code.Contains(':'))
                    {
                        code = domain + ":" + code;
                    }

                    if (options["requiresMods"] is JToken dependencies)
                    {
                        if (dependencies is not JObject dependencyObject)
                        {
                            throw new ArgumentException("requiresMods must be an object.");
                        }

                        foreach (JProperty property in dependencyObject.Properties())
                        {
                            if (property.Name is not ("allOf" or "anyOf" or "noneOf") || property.Value is not JArray list)
                            {
                                throw new ArgumentException("Invalid mod dependency.");
                            }

                            foreach (JToken mod in list)
                            {
                                if (mod.Type != JTokenType.String || string.IsNullOrWhiteSpace(mod.Value<string>()))
                                {
                                    throw new ArgumentException("Mod dependency must be a nonempty string.");
                                }
                            }
                        }

                        options.Remove("requiresMods");
                        if (!requirements.Matches(dependencyObject.ToObject<ModRequirement>()!))
                        {
                            continue;
                        }
                    }

                    displays.Register(Parse(code, options));
                    count++;
                }
                catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException or FormatException or OverflowException)
                {
                    warning($"Entry {index}: {exception.Message}");
                }
            }

            return count;
        }

        internal static AttributeDisplayDefinition Parse(string code, JToken token)
        {
            if (token is not JObject options)
            {
                throw new ArgumentException("display must be an object.");
            }

            Fields(options, "name", "description", "category", "categoryOrder", "order", "format", "precision", "unit",
                "color", "colorRules", "hideDefault", "hideAbsent", "useBaseValue", "valueOnly", "localizeValue",
                "trueText", "falseText", "minimumVisible", "maximumVisible", "targets",
                "valueFirst", "extraInfoOnly", "source", "sourceAttribute");
            List<AttributeDisplayColorRule> colors = [];
            if (options["colorRules"] is JToken rules)
            {
                if (rules is not JArray array)
                {
                    throw new ArgumentException("colorRules must be an array.");
                }

                foreach (JToken entry in array)
                {
                    if (entry is not JObject rule)
                    {
                        throw new ArgumentException("Expected color rule object.");
                    }

                    Fields(rule, "color", "minimum", "maximum");
                    colors.Add(new(String(rule, "color") ?? throw new ArgumentException("color is required."), Number(rule, "minimum"), Number(rule, "maximum")));
                }
            }

            AttributeTarget targets = AttributeTarget.All;
            if (options["targets"] is JToken targetToken)
            {
                if (targetToken is not JArray targetArray || targetArray.Count == 0)
                {
                    throw new ArgumentException("targets must be a nonempty array.");
                }

                targets = AttributeTarget.None;
                foreach (JToken target in targetArray)
                {
                    targets |= ReadEnum<AttributeTarget>(target);
                }
            }

            AttributeDisplayDefinition display = new(code, String(options, "name") ?? throw new ArgumentException("display.name is required."))
            {
                Description = String(options, "description"),
                Category = String(options, "category"),
                CategoryOrder = Integer(options, "categoryOrder", 0),
                Order = Integer(options, "order", 0),
                Format = options["format"] is JToken format ? ReadEnum<AttributeDisplayFormat>(format) : AttributeDisplayFormat.Number,
                Precision = Integer(options, "precision", 2),
                Unit = String(options, "unit"),
                Color = String(options, "color"),
                ColorRules = colors.AsReadOnly(),
                HideDefault = Boolean(options, "hideDefault", true),
                HideAbsent = Boolean(options, "hideAbsent", true),
                UseBaseValue = Boolean(options, "useBaseValue", false),
                ValueOnly = Boolean(options, "valueOnly", false),
                ValueFirst = Boolean(options, "valueFirst", false),
                ExtraInfoOnly = Boolean(options, "extraInfoOnly", false),
                Source = String(options, "source"),
                SourceAttribute = String(options, "sourceAttribute"),
                LocalizeValue = Boolean(options, "localizeValue", false),
                TrueText = String(options, "trueText"),
                FalseText = String(options, "falseText"),
                MinimumVisible = Number(options, "minimumVisible"),
                MaximumVisible = Number(options, "maximumVisible"),
                Targets = targets
            };
            AttributeDisplayService.Validate(display);
            return display;
        }

        private static void Fields(JObject options, params string[] names)
        {
            foreach (JProperty property in options.Properties())
            {
                if (Array.IndexOf(names, property.Name) < 0)
                {
                    throw new ArgumentException($"Unknown display field '{property.Name}'.");
                }
            }
        }

        private static string? String(JObject options, string name)
        {
            if (options[name] is not JToken value)
            {
                return null;
            }

            if (value.Type != JTokenType.String || string.IsNullOrWhiteSpace(value.Value<string>()))
            {
                throw new ArgumentException($"'{name}' must be a nonempty string.");
            }

            return value.Value<string>();
        }

        private static int Integer(JObject options, string name, int fallback)
        {
            if (options[name] is not JToken value)
            {
                return fallback;
            }

            if (value.Type != JTokenType.Integer || !int.TryParse(value.ToString(), out int number))
            {
                throw new ArgumentException($"'{name}' must be an integer.");
            }

            return number;
        }

        private static bool Boolean(JObject options, string name, bool fallback)
        {
            if (options[name] is not JToken value)
            {
                return fallback;
            }

            if (value.Type != JTokenType.Boolean)
            {
                throw new ArgumentException($"'{name}' must be boolean.");
            }

            return value.Value<bool>();
        }

        private static decimal? Number(JObject options, string name)
        {
            if (options[name] is not JToken value)
            {
                return null;
            }

            if (value.Type is not (JTokenType.Float or JTokenType.Integer))
            {
                throw new ArgumentException($"'{name}' must be numeric.");
            }

            return value.Value<decimal>();
        }

        private static T ReadEnum<T>(JToken value) where T : struct, Enum
        {
            if (value.Type == JTokenType.String)
            {
                foreach (string name in Enum.GetNames<T>())
                {
                    if (string.Equals(name, value.Value<string>(), StringComparison.OrdinalIgnoreCase))
                    {
                        return Enum.Parse<T>(name);
                    }
                }
            }

            throw new ArgumentException($"Unknown {typeof(T).Name} value.");
        }
    }
}
