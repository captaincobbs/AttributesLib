using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

using AttributesLib.API;
using AttributesLib.Behaviors;
using AttributesLib.Definitions;
using AttributesLib.Interactions;
using AttributesLib.PlayerStats.Combat;
using AttributesLib.Presentation;
using AttributesLib.Requirements;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace AttributesLib.Diagnostics
{
    internal sealed class AttributeDebugCommands(ICoreServerAPI server, AttributesAPI attributes)
    {
        private static readonly string[] Targets = ["held", "offhand", "actor", "block", "blockentity", "entity", "syncedentity", "world"];

        internal void Register()
        {
            CommandArgumentParsers parsers = server.ChatCommands.Parsers;
            IChatCommand command = server.ChatCommands.Create("attributes")
                .WithDescription("Inspect and edit AttributesLib data as a server administrator.")
                .RequiresPrivilege(Privilege.controlserver)
                .HandleWith(arguments => Run(_ => TextCommandResult.Success("Use /attributes list, inspect, modifiers, set, remove, playerstat, evaluate, interactions, or validate."), arguments));

            Add("list", "List registered attributes.", List, false, parsers.OptionalWord("prefix"));
            Add("inspect", "Show stored, base, and effective values.", Inspect, true, parsers.WordRange("target", Targets), parsers.OptionalWord("attribute"));
            Add("modifiers", "Show the active modifiers for an attribute.", Modifiers, true, parsers.WordRange("target", Targets), parsers.Word("attribute"));
            Add("set", "Set the base value from a JSON literal.", Set, true, parsers.WordRange("target", Targets), parsers.Word("attribute"), parsers.All("value"));
            Add("remove", "Remove a stored base value.", Remove, true, parsers.WordRange("target", Targets), parsers.Word("attribute"));
            Add("playerstat", "Show your stats or temporarily set [player] <stat> <value or clear>.", PlayerStat, false, parsers.OptionalWord("player or stat"), parsers.OptionalWord("stat or value"), parsers.OptionalWord("value or clear"));
            Add("evaluate", "Evaluate a JSON expression against the selected store.", Evaluate, true, parsers.WordRange("target", Targets), parsers.All("expression"));
            Add("interactions", "List registered interactions.", ListInteractions, false, parsers.OptionalWord("trigger"));
            Add("validate", "Check attribute serializers and display targets.", Validate, false);

            void Add(string name, string description, OnCommandDelegate handler, bool requiresPlayer, params ICommandArgumentParser[] arguments)
            {
                IChatCommand subcommand = command.BeginSubCommand(name).WithDescription(description).RequiresPrivilege(Privilege.controlserver);
                if (requiresPlayer)
                {
                    subcommand.RequiresPlayer();
                }

                subcommand.WithArgs(arguments).HandleWith(arguments => Run(handler, arguments)).EndSubCommand();
            }
        }

        private static TextCommandResult Run(OnCommandDelegate handler, TextCommandCallingArgs arguments)
        {
            Caller caller = arguments.Caller;
            if (caller.Type != EnumCallerType.Console && (caller.Type != EnumCallerType.Player || caller.Player?.HasPrivilege(Privilege.controlserver) != true))
            {
                return TextCommandResult.Error("This command requires a server administrator or the server console.");
            }

            try
            {
                return handler(arguments);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or
                ArithmeticException or FormatException or JsonException or IOException or KeyNotFoundException)
            {
                return TextCommandResult.Error(DiagnosticValue.Format(exception.Message));
            }
        }

        private TextCommandResult List(TextCommandCallingArgs arguments)
        {
            string prefix = arguments[0] as string ?? "";
            return Lines(attributes.Registry.Definitions
                .Where(definition => definition.Code.StartsWith(prefix, StringComparison.Ordinal))
                .OrderBy(definition => definition.Code, StringComparer.Ordinal)
                .Select(definition => $"{DiagnosticValue.Format(definition.Code)} ({definition.ValueType.Name}, {definition.Targets})"), "No matching attributes.");
        }

        private TextCommandResult Inspect(TextCommandCallingArgs arguments)
        {
            IAttributeStore store = GetStore(arguments);
            if (arguments[1] is string { Length: > 0 } code)
            {
                return TextCommandResult.Success(Describe(FindDefinition(code, store), store));
            }

            return Lines(attributes.Registry.Definitions
                .Where(definition => (definition.Targets & store.Target) != 0)
                .OrderBy(definition => definition.Code, StringComparer.Ordinal)
                .Select(definition => Describe(definition, store)), "No attributes registered for this target.");
        }

        private static string Describe(IAttributeDefinition definition, IAttributeStore store)
        {
            string persisted = "(absent)";
            if (store.Contains(definition.Code))
            {
                persisted = definition is IAttributeDiagnostics diagnostics && diagnostics.TryGetStoredValue(store, out object? stored)
                    ? DiagnosticValue.Format(stored)
                    : "(invalid or unreadable)";
            }

            string baseValue = DiagnosticValue.Format(definition.ReadRequirementValue(store, true));
            string effective = DiagnosticValue.Format(definition.ReadRequirementValue(store, false));
            return $"{DiagnosticValue.Format(definition.Code)} | stored {persisted} | base {baseValue} | effective {effective}";
        }

        private TextCommandResult Modifiers(TextCommandCallingArgs arguments)
        {
            IAttributeStore store = GetStore(arguments);
            IAttributeDefinition definition = FindDefinition((string)arguments[1], store);
            return store is IAttributeModifierStore modifiers && definition is IAttributeDiagnostics diagnostics
                ? Lines(diagnostics.DescribeModifiers(modifiers), "No active modifiers.")
                : TextCommandResult.Error("This store does not expose modifiers.");
        }

        private TextCommandResult Set(TextCommandCallingArgs arguments)
        {
            IAttributeStore store = GetStore(arguments);
            IAttributeDefinition definition = FindDefinition((string)arguments[1], store);
            if (definition is not IAttributeDiagnostics diagnostics)
            {
                return TextCommandResult.Error("This definition does not support editing from JSON.");
            }

            diagnostics.SetFromJson(store, JToken.Parse((string)arguments[2]));
            return TextCommandResult.Success($"Set {DiagnosticValue.Format(definition.Code)} to {DiagnosticValue.Format(definition.ReadRequirementValue(store, true))}.");
        }

        private TextCommandResult Remove(TextCommandCallingArgs arguments)
        {
            IAttributeStore store = GetStore(arguments);
            IAttributeDefinition definition = FindDefinition((string)arguments[1], store);
            return TextCommandResult.Success(store.Remove(definition.Code) ? "Removed the stored value." : "No stored value to remove.");
        }

        private TextCommandResult PlayerStat(TextCommandCallingArgs arguments)
        {
            const string source = "attributeslib:debug";
            string? first = arguments[0] as string;
            string? second = arguments[1] as string;
            string? third = arguments[2] as string;
            IPlayer? player = arguments.Caller.Player;
            string? code = first;
            string? input = second;
            if (!string.IsNullOrEmpty(third))
            {
                player = server.World.AllOnlinePlayers.FirstOrDefault(candidate =>
                    string.Equals(candidate.PlayerName, first, StringComparison.OrdinalIgnoreCase));
                if (player is null)
                {
                    return TextCommandResult.Error($"No player named {DiagnosticValue.Format(first)}.");
                }

                code = second;
                input = third;
            }

            if (player?.Entity is not { Stats: not null } entity)
            {
                return TextCommandResult.Error("Can only be used on a loaded player. Use [player] <stat> <value or clear> from the server console.");
            }

            ICharacterAttributeStore store = attributes.GetCharacterStore(entity);
            string playerName = DiagnosticValue.Format(player.PlayerName);
            if (string.IsNullOrEmpty(code))
            {
                string stats = string.Join("\n", entity.Stats.OrderBy(entry => entry.Key, StringComparer.Ordinal)
                    .Select(entry => $"{DiagnosticValue.Format(entry.Key)} = {DiagnosticValue.Format(entry.Value.GetBlended())}"));
                return TextCommandResult.Success($"{playerName}:\n{(stats.Length == 0 ? "No active player stats." : stats)}");
            }

            if (string.Equals(input, "clear", StringComparison.OrdinalIgnoreCase))
            {
                store.RemoveModifier(code, source);
            }
            else if (!string.IsNullOrEmpty(input))
            {
                if (!double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                {
                    return TextCommandResult.Error("Enter a numeric value or clear.");
                }

                bool isResistance = DamageResistancePatch.IsResistanceStat(code);
                float minimum = isResistance ? DamageResistancePatch.MinimumResistance : -float.MaxValue;
                float maximum = isResistance ? DamageResistancePatch.MaximumResistance : float.MaxValue;
                if (!double.IsFinite(value) || value < minimum || value > maximum)
                {
                    return TextCommandResult.Error($"{DiagnosticValue.Format(code)} is out of range. Enter a value from {DiagnosticValue.Format(minimum)} to {DiagnosticValue.Format(maximum)}.");
                }

                float unmodified = 1f;
                EntityFloatStats? category = entity.Stats.FirstOrDefault(stat => stat.Key == code).Value;
                if (category is not null)
                {
                    if (category.BlendType is not (EnumStatBlendType.FlatSum or EnumStatBlendType.WeightedSum))
                    {
                        return TextCommandResult.Error($"An absolute value cannot be set for the {category.BlendType} blend type.");
                    }

                    unmodified = 0f;
                    foreach ((string key, EntityStat<float> stat) in category.ValuesByKey)
                    {
                        if (key != source)
                        {
                            unmodified += category.BlendType == EnumStatBlendType.WeightedSum ? stat.Value * stat.Weight : stat.Value;
                        }
                    }
                }

                float offset = (float)value - unmodified;
                if (!float.IsFinite(offset))
                {
                    return TextCommandResult.Error($"The requested value is out of range for the current {DiagnosticValue.Format(code)} modifiers.");
                }

                store.SetModifier(code, source, offset, persistent: false);
                return TextCommandResult.Success($"{playerName}: {DiagnosticValue.Format(code)} was set to {DiagnosticValue.Format(store.GetEffective(code))}");
            }

            return TextCommandResult.Success($"{playerName}: {DiagnosticValue.Format(code)} = {DiagnosticValue.Format(store.GetEffective(code))}");
        }

        private TextCommandResult Evaluate(TextCommandCallingArgs arguments)
        {
            IPlayer player = arguments.Caller.Player;
            IAttributeStore store = GetStore(arguments);
            AttributeRequirementContext context = new(player.Entity);
            context.AddStore("selected", store);
            context.AddStore("actor", attributes.GetStore(player.Entity));
            context.AddCharacter("actor", attributes.GetCharacterStore(player.Entity));
            if (player.InventoryManager.ActiveHotbarSlot is { Empty: false } heldSlot)
            {
                context.AddStore("heldItem", attributes.GetStore(heldSlot));
            }

            AttributeExpression expression = AttributeExpression.Parse(JToken.Parse((string)arguments[1]));
            return TextCommandResult.Success(DiagnosticValue.Format(expression.Evaluate(context, attributes.Registry)));
        }

        private TextCommandResult ListInteractions(TextCommandCallingArgs arguments)
        {
            string? trigger = arguments[0] as string;
            return Lines(attributes.RegisteredInteractions.Definitions
                .Where(definition => string.IsNullOrEmpty(trigger) || definition.Trigger == trigger)
                .OrderBy(definition => definition.Trigger, StringComparer.Ordinal)
                .ThenByDescending(definition => definition.Priority)
                .ThenBy(definition => definition.Code, StringComparer.Ordinal)
                .Select(definition => $"{DiagnosticValue.Format(definition.Code)} | {DiagnosticValue.Format(definition.Trigger)} | priority {definition.Priority}"),
                "No matching interactions.");
        }

        private TextCommandResult Validate(TextCommandCallingArgs arguments)
        {
            List<string> problems = [];
            foreach (IAttributeDefinition definition in attributes.Registry.Definitions)
            {
                if (!attributes.Serializers.Contains(definition.ValueType))
                {
                    problems.Add($"{DiagnosticValue.Format(definition.Code)} has no {definition.ValueType.Name} serializer.");
                }
            }

            foreach (AttributeDisplayDefinition display in attributes.Displays.Definitions)
            {
                if (!attributes.Registry.TryGet(display.Attribute, out IAttributeDefinition? definition) || definition is null)
                {
                    problems.Add($"Display {DiagnosticValue.Format(display.Attribute)} has no registered attribute.");
                }
                else if ((display.Targets & definition.Targets) == 0)
                {
                    problems.Add($"Display {DiagnosticValue.Format(display.Attribute)} has no compatible targets.");
                }
            }

            return Lines(problems.OrderBy(problem => problem, StringComparer.Ordinal), "All registered attributes have serializers and display targets are valid.");
        }

        private IAttributeDefinition FindDefinition(string code, IAttributeStore store)
        {
            if (!attributes.Registry.TryGet(code, out IAttributeDefinition? definition) || definition is null)
            {
                throw new ArgumentException($"Unknown attribute '{code}'.");
            }

            if ((definition.Targets & store.Target) == 0)
            {
                throw new ArgumentException($"'{code}' does not support {store.Target}.");
            }

            return definition;
        }

        private IAttributeStore GetStore(TextCommandCallingArgs arguments)
        {
            IPlayer player = arguments.Caller.Player ?? throw new InvalidOperationException("A player is required for this command.");
            return (string)arguments[0] switch
            {
                "held" => GetItemStore(player.InventoryManager.ActiveHotbarSlot),
                "offhand" => GetItemStore(player.InventoryManager.OffhandHotbarSlot),
                "actor" => attributes.GetStore(player.Entity),
                "entity" => attributes.GetStore(player.CurrentEntitySelection?.Entity ??
                    throw new InvalidOperationException("Look at an entity first.")),
                "syncedentity" => attributes.GetStore(player.CurrentEntitySelection?.Entity ??
                    throw new InvalidOperationException("Look at an entity first."), AttributeSynchronization.Synchronized),
                "block" => attributes.GetStore(player.CurrentBlockSelection?.Position ??
                    throw new InvalidOperationException("Look at a block first.")),
                "blockentity" => GetBlockEntityStore(player),
                "world" => attributes.GetWorldStore(),
                _ => throw new ArgumentException("Unknown attribute target.")
            };
        }

        private IAttributeStore GetBlockEntityStore(IPlayer player)
        {
            BlockPos position = player.CurrentBlockSelection?.Position ?? throw new InvalidOperationException("Look at a block first.");
            BlockEntity? blockEntity = server.World.BlockAccessor.GetBlockEntity(position);
            if (blockEntity?.GetBehavior<BlockEntityAttributeBehavior>() is null)
            {
                throw new InvalidOperationException("The selected block has no AttributesLib block entity store.");
            }

            return attributes.GetStore(blockEntity);
        }

        private IAttributeStore GetItemStore(ItemSlot? slot)
        {
            return slot is { Empty: false } ? attributes.GetStore(slot) : throw new InvalidOperationException("The item slot is empty.");
        }

        private static TextCommandResult Lines(IEnumerable<string> lines, string fallback)
        {
            string text = string.Join("\n", lines);
            return TextCommandResult.Success(text.Length == 0 ? fallback : text);
        }
    }
}
