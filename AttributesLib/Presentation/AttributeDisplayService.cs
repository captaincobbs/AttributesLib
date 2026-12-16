using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using System.Text;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Exceptions;

namespace AttributesLib.Presentation
{
    internal sealed class AttributeDisplayService : IAttributeDisplayService
    {
        private readonly IAttributeRegistry _registry;
        private readonly Func<string, string?> _translate;
        private readonly Action<string>? _warning;
        private readonly Dictionary<string, AttributeDisplayDefinition> _displays = new(StringComparer.Ordinal);
        private readonly Dictionary<string, AttributeDisplayDefinition> _shortNames = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, string> _localized = new(StringComparer.Ordinal);
        private readonly HashSet<string> _reported = new(StringComparer.Ordinal);
        private readonly HashSet<string> _sourceAttributes = new(StringComparer.Ordinal);
        private AttributeDisplayDefinition[]? _ordered;
        private IReadOnlyCollection<AttributeDisplayDefinition>? _definitionView;

        internal AttributeDisplayService(IAttributeRegistry registry, Func<string, string?> translate, Action<string>? warning = null)
        {
            _registry = registry;
            _translate = translate;
            _warning = warning;
        }

        public IReadOnlyCollection<AttributeDisplayDefinition> Definitions
        {
            get
            {
                if (_definitionView is not null)
                {
                    return _definitionView;
                }

                AttributeDisplayDefinition[] definitions = _ordered ?? Sort();
                return _ordered is null ? Array.AsReadOnly(definitions) : _definitionView ??= Array.AsReadOnly(definitions);
            }
        }

        public string FormatValue(string attribute, decimal value, bool signed = false, bool applyValueOffset = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(attribute);
            AttributeDisplayDefinition? display = FindDisplay(attribute);
            if (display is not { } configured)
            {
                return FormatFallback(value, signed);
            }

            return FormatValue(configured, value, signed, applyValueOffset);
        }

        private string FormatValue(AttributeDisplayDefinition configured, decimal value, bool signed, bool applyValueOffset)
        {
            decimal formattedValue = applyValueOffset ? value + configured.ValueOffset : value;
            AttributeDisplayDefinition displayForValue = applyValueOffset && configured.TotalFormat is { } totalFormat
                ? configured with { Format = totalFormat }
                : configured;
            object valueToFormat = displayForValue.Format == AttributeDisplayFormat.Boolean ? value > 0m : formattedValue;
            string formatted = Format(displayForValue, valueToFormat, Numeric(valueToFormat))
                ?? value.ToString("0.##", CultureInfo.CurrentCulture);

            if (displayForValue.Format != AttributeDisplayFormat.Boolean && signed && value > 0 && !formatted.StartsWith('+'))
            {
                formatted = "+" + formatted;
            }
            return formatted;
        }

        private static string FormatFallback(decimal value, bool signed)
            => (signed && value > 0 ? "+" : "") + value.ToString("0.##", CultureInfo.CurrentCulture);

        public string FormatTraitText(string attribute, decimal value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(attribute);
            AttributeDisplayDefinition? display = FindDisplay(attribute);
            string formatted = display is null ? FormatValue(attribute, value, signed: true) : FormatValue(display, value, signed: true, applyValueOffset: false);
            string name = display is null ? Localize("statname-" + attribute, attribute) : Localize(display.Name);
            string template = display?.TraitTextTemplate is { Length: > 0 } configured ? Localize(configured) :
                display?.Format == AttributeDisplayFormat.Boolean ? "{name}" : "{x} {name}";
            return template.Replace("{x}", formatted, StringComparison.Ordinal)
                .Replace("{name}", name, StringComparison.Ordinal);
        }

        private AttributeDisplayDefinition? FindDisplay(string attribute)
        {
            if (_displays.TryGetValue(attribute, out AttributeDisplayDefinition? display))
            {
                return display;
            }

            if (attribute.Contains(':'))
            {
                return null;
            }

            if (_displays.TryGetValue("attributeslib:" + attribute, out display))
            {
                return display;
            }

            return _shortNames.TryGetValue(attribute, out display) ? display : null;
        }

        public void Register(AttributeDisplayDefinition definition)
        {
            ArgumentNullException.ThrowIfNull(definition);
            if (_ordered is not null)
            {
                throw new RegistryLockedException("Attribute display registration has closed.");
            }

            Validate(definition);
            AttributeDisplayDefinition copy = definition with { ColorRules = Array.AsReadOnly(definition.ColorRules.ToArray()) };
            if (!_displays.TryAdd(copy.Attribute, copy))
            {
                throw new ArgumentException($"Display for '{copy.Attribute}' is already registered.");
            }

            string shortName = copy.Attribute[(copy.Attribute.LastIndexOf(':') + 1)..];
            _shortNames.TryAdd(shortName, copy);

            if (copy.SourceAttribute is { } sourceAttribute)
            {
                _sourceAttributes.Add(sourceAttribute);
            }
        }

        internal static void Validate(AttributeDisplayDefinition definition)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(definition.Attribute);
            ArgumentException.ThrowIfNullOrWhiteSpace(definition.Name);
            if (!Enum.IsDefined(definition.Format) || definition.TotalFormat is { } totalFormat && !Enum.IsDefined(totalFormat) ||
                !Enum.IsDefined(definition.RoundingMethod) || definition.Precision is < 0 or > 8 ||
                definition.Targets == AttributeTarget.None || (definition.Targets & ~AttributeTarget.All) != 0 ||
                definition.MinimumVisible > definition.MaximumVisible || !ValidColor(definition.Color) ||
                definition.ColorRules is null)
            {
                throw new ArgumentException("Invalid attribute display options.");
            }

            foreach (AttributeDisplayColorRule? rule in definition.ColorRules)
            {
                if (rule is null || rule.Color is null || !ValidColor(rule.Color) || rule.Minimum > rule.Maximum)
                {
                    throw new ArgumentException("Invalid attribute display color rule.");
                }
            }
        }

        private static bool ValidColor(string? color) => color is null || color.Length == 7 && color[0] == '#' && color.Skip(1).All(Uri.IsHexDigit);

        private AttributeDisplayDefinition[] Sort()
        {
            return [.. _displays.Values.OrderBy(value => value.CategoryOrder)
                .ThenBy(value => value.Category ?? "", StringComparer.Ordinal)
                .ThenBy(value => value.Order)
                .ThenBy(value => value.Attribute, StringComparer.Ordinal)];
        }

        internal void Lock()
        {
            _ordered = Sort();
            _definitionView = Array.AsReadOnly(_ordered);
        }

        private string Localize(string key, string? fallback = null)
        {
            if (_localized.TryGetValue(key, out string? cached))
            {
                return cached;
            }

            try
            {
                string? translated = _translate(key);
                if (!string.IsNullOrEmpty(translated) && !string.Equals(translated, key, StringComparison.Ordinal))
                {
                    return _localized.GetOrAdd(key, translated);
                }

                return fallback ?? key;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                // The language table may not be initialized in headless or early UI contexts.
                return fallback ?? key;
            }
        }

        public IReadOnlyList<AttributeDisplayLine> GetLines(params IAttributeStore[] stores) => GetLines(false, stores);

        private IReadOnlyList<AttributeDisplayLine> GetLines(bool extraInfo, IAttributeStore[] stores)
        {
            ArgumentNullException.ThrowIfNull(stores);
            List<AttributeDisplayLine> lines = [];
            foreach (AttributeDisplayDefinition display in _ordered ?? Sort())
            {
                if (display.ExtraInfoOnly && !extraInfo)
                {
                    continue;
                }

                if (!_registry.TryGet(display.Attribute, out IAttributeDefinition? definition) || definition is null)
                {
                    // Player-stat display metadata is also used by trait and status panels, but
                    // those vanilla stats are not definitions in the persistent attribute registry.
                    continue;
                }

                foreach (IAttributeStore store in stores)
                {
                    if (store is null || (store.Target & definition.Targets & display.Targets) == 0)
                    {
                        continue;
                    }

                    try
                    {
                        AttributeDisplayLine? line = CreateLine(display, definition, store);
                        if (line is not null)
                        {
                            lines.Add(line);
                            break; // A block and its block entity can share a definition.
                        }
                    }
                    catch (Exception exception)
                    {
                        Report(display.Attribute, exception.Message);
                    }
                }
            }

            if (extraInfo)
            {
                AppendStoredAttributes(lines, stores);
            }

            return lines;
        }

        private void AppendStoredAttributes(List<AttributeDisplayLine> lines, IAttributeStore[] stores)
        {
            foreach (IAttributeDefinition definition in _registry.Definitions.OrderBy(definition => definition.Code, StringComparer.Ordinal))
            {
                if (_displays.ContainsKey(definition.Code) || _sourceAttributes.Contains(definition.Code))
                {
                    continue;
                }

                foreach (IAttributeStore store in stores)
                {
                    if (store is null || (definition.Targets & store.Target) == 0)
                    {
                        continue;
                    }

                    try
                    {
                        object? value = definition.ReadRequirementValue(store, false);
                        if (value is not null && definition.IsValid(value) &&
                            (definition.HasValue(store) || !Equals(value, definition.DefaultValue)))
                        {
                            string text = Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";
                            lines.Add(new(definition.Code, Localize("attributeslib:display-attributes", "Attributes"), definition.Code, text, null, null, false));
                            break;
                        }
                    }
                    catch (Exception exception)
                    {
                        Report(definition.Code, exception.Message);
                    }
                }
            }
        }

        private void Report(string code, string message)
        {
            // A broken custom formatter must not repeatedly log or break the UI.
            lock (_reported)
            {
                if (_reported.Add(code))
                {
                    _warning?.Invoke($"AttributesLib: display '{code}': {message}");
                }
            }
        }

        private AttributeDisplayLine? CreateLine(AttributeDisplayDefinition display, IAttributeDefinition definition, IAttributeStore store)
        {
            object? value = definition.ReadRequirementValue(store, display.UseBaseValue);
            if (value is null || !definition.IsValid(value))
            {
                return null;
            }

            bool defaultValue = Equals(value, definition.DefaultValue);
            if (display.HideDefault && defaultValue || display.HideAbsent && defaultValue && !definition.HasValue(store))
            {
                return null;
            }

            decimal? numeric = Numeric(value);
            if (display.MinimumVisible is decimal minimum && (numeric is null || numeric < minimum) ||
                display.MaximumVisible is decimal maximum && (numeric is null || numeric > maximum))
            {
                return null;
            }

            AttributeDisplayContext context = new(definition, store, value);
            if (display.VisibleWhen?.Invoke(context) == false)
            {
                return null;
            }

            decimal? displayNumeric = numeric is decimal raw ? raw + display.ValueOffset : null;
            string? formatted = display.Formatter is not null ? display.Formatter(context) : Format(display, value, displayNumeric);
            if (string.IsNullOrEmpty(formatted))
            {
                return null;
            }

            string? color = display.Color;
            if (numeric is decimal number)
            {
                foreach (AttributeDisplayColorRule rule in display.ColorRules)
                {
                    if ((rule.Minimum is null || number >= rule.Minimum) && (rule.Maximum is null || number <= rule.Maximum))
                    {
                        color = rule.Color;
                        break;
                    }
                }
            }

            string? source = display.Source;
            if (display.SourceAttribute is { } sourceCode && _registry.TryGet(sourceCode, out IAttributeDefinition? sourceDefinition) &&
                sourceDefinition is not null && (sourceDefinition.Targets & store.Target) != 0 &&
                sourceDefinition.ReadRequirementValue(store, false) is string { Length: > 0 } storedSource)
            {
                source = storedSource;
            }

            return new AttributeDisplayLine(display.Attribute, display.Category is null ? null : Localize(display.Category),
                Localize(display.Name), formatted, display.Description is null ? null : Localize(display.Description), color, display.ValueOnly)
            {
                ValueFirst = display.ValueFirst,
                Source = source is null ? null : Localize(source)
            };
        }

        private static decimal? Numeric(object value)
        {
            try
            {
                return value switch
                {
                    int number => number,
                    long number => number,
                    decimal number => number,
                    float number when float.IsFinite(number) => (decimal)number,
                    double number when double.IsFinite(number) => (decimal)number,
                    _ => null
                };
            }
            catch (OverflowException)
            {
                return null;
            }
        }

        private string? Format(AttributeDisplayDefinition display, object value, decimal? numeric)
        {
            if (display.Format == AttributeDisplayFormat.Boolean && value is bool boolean)
            {
                return boolean ? Localize(display.TrueText ?? "attributeslib:display-true", display.TrueText ?? "True") : Localize(display.FalseText ?? "attributeslib:display-false", display.FalseText ?? "False");
            }

            if (display.Format == AttributeDisplayFormat.Text && value is string text)
            {
                return display.LocalizeValue ? Localize(text) : text;
            }

            if (numeric is not decimal number)
            {
                return null;
            }

            string FormatNumber(decimal candidate) => Round(candidate, display.Precision, display.RoundingMethod)
                .ToString("0." + new string('#', display.Precision), CultureInfo.CurrentCulture);
            string Signed(decimal candidate) => (candidate > 0 ? "+" : "") + FormatNumber(candidate);
            string? formatted = display.Format switch
            {
                AttributeDisplayFormat.Number => FormatNumber(number),
                AttributeDisplayFormat.SignedNumber => Signed(number),
                AttributeDisplayFormat.Percentage => FormatNumber(number * 100) + "%",
                AttributeDisplayFormat.SignedPercentage => Signed(number * 100) + "%",
                AttributeDisplayFormat.ReductionPercentage => FormatNumber(-Math.Clamp(number, 0m, 1m) * 100m) + "%",
                AttributeDisplayFormat.Multiplier => "×" + FormatNumber(number),
                AttributeDisplayFormat.RelativeMultiplier => Signed((number - 1) * 100) + "%",
                AttributeDisplayFormat.Temperature => FormatNumber(number) + "°C",
                AttributeDisplayFormat.Duration when number >= 3600 => FormatNumber(number / 3600) + " " + Localize("attributeslib:display-hours", "h"),
                AttributeDisplayFormat.Duration when number >= 60 => FormatNumber(number / 60) + " " + Localize("attributeslib:display-minutes", "min"),
                AttributeDisplayFormat.Duration => FormatNumber(number) + " " + Localize("attributeslib:display-seconds", "s"),
                _ => null
            };

            return formatted is not null && display.Unit is { } unit ? formatted + " " + Localize(unit) : formatted;
        }

        private static decimal Round(decimal value, int precision, AttributeRoundingMethod method)
        {
            decimal scale = (decimal)Math.Pow(10, precision);
            decimal scaled = value * scale;
            decimal result = method switch
            {
                AttributeRoundingMethod.Truncate => decimal.Truncate(scaled),
                AttributeRoundingMethod.ToEven => decimal.Round(scaled, 0, MidpointRounding.ToEven),
                AttributeRoundingMethod.AwayFromZero => decimal.Round(scaled, 0, MidpointRounding.AwayFromZero),
                AttributeRoundingMethod.Ceiling => decimal.Ceiling(scaled),
                AttributeRoundingMethod.Floor => decimal.Floor(scaled),
                _ => decimal.Truncate(scaled)
            };
            return result / scale;
        }

        public string GetText(bool includeDescriptions, params IAttributeStore[] stores) => GetHoverText(includeDescriptions, false, stores);

        internal string GetHoverText(bool includeDescriptions, bool extraInfo, params IAttributeStore[] stores)
        {
            StringBuilder text = new();
            string? category = null;
            foreach (AttributeDisplayLine line in GetLines(extraInfo, stores))
            {
                if (line.Category != category)
                {
                    category = line.Category;
                    if (category is not null)
                    {
                        text.Append("<strong>").Append(Escape(category)).AppendLine("</strong>");
                    }
                }

                string value = Escape(line.Value);
                if (line.Color is not null)
                {
                    value = $"<font color=\"{line.Color}\">{value}</font>";
                }

                if (line.ValueOnly)
                {
                    text.Append(value);
                }
                else if (line.ValueFirst)
                {
                    text.Append(value).Append(' ').Append(Escape(line.Name));
                }
                else
                {
                    text.Append(Escape(line.Name)).Append(": ").Append(value);
                }

                if (line.Source is { } source)
                {
                    text.Append(' ').Append(Escape(Localize("attributeslib:display-from", "from"))).Append(' ').Append(Escape(source));
                }

                text.AppendLine();
                if (includeDescriptions && !string.IsNullOrEmpty(line.Description))
                {
                    text.AppendLine(Escape(line.Description));
                }
            }

            return text.ToString().TrimEnd();
        }

        // Treat localization, custom formatters and saved strings as plain text.
        private static string Escape(string value) => new string([.. value.Select(character => char.IsControl(character) ? ' ' : character)]).Replace("<", "&lt;").Replace(">", "&gt;");
    }
}
