using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;

namespace AttributesLib.Interactions
{
    internal static class BuiltInInteractionActions
    {
        internal static void Register(AttributeInteractionActionRegistry actions, IAttributeRegistry registry, System.Func<ItemStack, IAttributeStore> createStore, EnumAppSide side = EnumAppSide.Server, ICharacterEffectService? characterEffects = null)
        {
            actions.ExecuteStaged = (context, prepare) =>
            {
                if (side != EnumAppSide.Server || context.Actor is { } actor && actor.World?.Side != EnumAppSide.Server)
                {
                    return false;
                }

                AttributeInteractionTransaction transaction = new(context, registry, createStore, Random.Shared);
                try
                {
                    if (!prepare(transaction))
                    {
                        return false;
                    }
                }
                catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or ArithmeticException or FormatException)
                {
                    // Preparation did not touch live objects.
                    return false;
                }

                // Commit exceptions must propagate: observers may already have seen changes.
                return transaction.Commit();
            };

            actions.Register("attributeslib:set-attribute", parameters => AttributeAction(parameters, registry, "set"));
            actions.Register("attributeslib:modify-attribute", parameters => AttributeAction(parameters, registry, "modify"));
            actions.Register("attributeslib:remove-attribute", parameters => AttributeAction(parameters, registry, "remove"));
            actions.Register("attributeslib:apply-character-effect", parameters =>
            {
                ActionParameters.Fields(parameters, "attribute", "source", "category", "value", "durationSeconds", "permanent", "stackingPolicy", "consume");
                string attribute = ActionParameters.String(parameters, "attribute");
                string source = ActionParameters.String(parameters, "source");
                string category = ActionParameters.String(parameters, "category");
                AttributeExpression value = AttributeExpression.Parse(ActionParameters.Required(parameters, "value"));
                AttributeExpression? duration = parameters["durationSeconds"] is JToken durationToken
                    ? AttributeExpression.Parse(durationToken)
                    : null;
                if (duration is null && (bool?)parameters["permanent"] != true)
                {
                    throw new ArgumentException("Specify durationSeconds or set permanent to true.");
                }

                if (parameters["permanent"] is JToken permanentToken && permanentToken.Type != JTokenType.Boolean)
                {
                    throw new ArgumentException("The permanent field must be a boolean.");
                }

                bool permanent = (bool?)parameters["permanent"] == true;
                if (permanent && duration is not null)
                {
                    throw new ArgumentException("A permanent character effect cannot also specify durationSeconds.");
                }

                string policyText = parameters["stackingPolicy"]?.Value<string>() ?? nameof(CharacterEffectStackingPolicy.RefreshDuration);
                if (parameters["consume"] is JToken consumeToken && consumeToken.Type != JTokenType.Boolean)
                {
                    throw new ArgumentException("The consume field must be a boolean.");
                }

                bool consume = (bool?)parameters["consume"] ?? false;
                if (!Enum.TryParse(policyText, ignoreCase: true, out CharacterEffectStackingPolicy policy) || !Enum.IsDefined(policy))
                {
                    throw new ArgumentException($"Unknown character-effect stacking policy '{policyText}'.");
                }

                return new AttributeInteractionAction(context =>
                {
                    if (characterEffects is null || side != EnumAppSide.Server || context.Actor is not EntityPlayer player)
                    {
                        return false;
                    }

                    if (consume && context.HeldItem?.Itemstack is null)
                    {
                        return false;
                    }

                    float modifier = (float)value.Evaluate(context.Requirements, registry);
                    CharacterEffectDefinition effect = permanent
                        ? CharacterEffectDefinition.Permanent(attribute, source, category, modifier, policy)
                        : new CharacterEffectDefinition(attribute, source, category, modifier,
                            (double)duration!.Evaluate(context.Requirements, registry), policy);
                    characterEffects.Apply(player, effect);
                    if (consume)
                    {
                        context.HeldItem!.TakeOut(1);
                        context.HeldItem.MarkDirty();
                    }

                    return true;
                });
            });
            actions.Register("attributeslib:remove-character-effects", parameters =>
            {
                ActionParameters.Fields(parameters, "category", "source");
                string? category = parameters["category"]?.Value<string>();
                string? source = parameters["source"]?.Value<string>();
                if ((string.IsNullOrWhiteSpace(category) ? 0 : 1) + (string.IsNullOrWhiteSpace(source) ? 0 : 1) != 1)
                {
                    throw new ArgumentException("Specify exactly one of category or source.");
                }

                return new AttributeInteractionAction(context => characterEffects is not null && context.Actor is EntityPlayer player && side == EnumAppSide.Server &&
                    (category is not null ? characterEffects.RemoveCategory(player, category) : characterEffects.RemoveSource(player, source!)) > 0);
            });
            actions.Register("attributeslib:transfer-attribute", parameters =>
            {
                ActionParameters.Fields(parameters, "source", "target", "attribute");
                string source = ActionParameters.String(parameters, "source");
                string target = ItemTarget(parameters);
                string code = ActionParameters.String(parameters, "attribute");
                return AttributeInteractionAction.Staged(transaction =>
                {
                    IAttributeDefinition definition = Definition(registry, code);
                    object? value = definition.ReadRequirementValue(transaction.ReadStore(source), true);
                    return Write(transaction.EditItemAttributes(target), definition, value);
                });
            });

            actions.Register("attributeslib:require-item", parameters =>
            {
                ActionParameters.Fields(parameters, "target", "code", "minQuantity", "maxQuantity");
                string target = ItemTarget(parameters);
                string code = ActionParameters.String(parameters, "code");
                AttributeExpression minimum = AttributeExpression.Parse(parameters["minQuantity"] ?? new JValue(1));
                AttributeExpression? maximum = parameters["maxQuantity"] is { } limit ? AttributeExpression.Parse(limit) : null;
                return AttributeInteractionAction.Staged(transaction =>
                {
                    ItemStack? stack = transaction.GetItem(target);
                    return stack is not null && stack.Collectible.Code.ToString() == code &&
                        stack.StackSize >= PositiveInteger(transaction.Evaluate(minimum)) &&
                        (maximum is null || stack.StackSize <= PositiveInteger(transaction.Evaluate(maximum)));
                });
            });

            actions.Register("attributeslib:consume-item", parameters =>
            {
                ActionParameters.Fields(parameters, "target", "quantity", "code");
                string target = ItemTarget(parameters);
                string? expected = parameters["code"] is null ? null : ActionParameters.String(parameters, "code");
                AttributeExpression quantity = AttributeExpression.Parse(ActionParameters.Required(parameters, "quantity"));
                return AttributeInteractionAction.Staged(transaction =>
                {
                    ItemStack? stack = transaction.GetItem(target);
                    int amount = PositiveInteger(transaction.Evaluate(quantity));
                    if (stack is null || stack.StackSize < amount || expected is not null && stack.Collectible.Code.ToString() != expected)
                    {
                        return false;
                    }

                    stack.StackSize -= amount;
                    transaction.SetItem(target, stack.StackSize == 0 ? null : stack);
                    return true;
                });
            });

            actions.Register("attributeslib:damage-item", parameters =>
            {
                ActionParameters.Fields(parameters, "target", "quantity");
                string target = ItemTarget(parameters);
                AttributeExpression quantity = AttributeExpression.Parse(ActionParameters.Required(parameters, "quantity"));
                return AttributeInteractionAction.Staged(transaction =>
                {
                    ItemStack? stack = transaction.GetItem(target);
                    int amount = PositiveInteger(transaction.Evaluate(quantity));
                    if (stack is null || stack.StackSize != 1 || stack.Collectible.GetMaxDurability(stack) <= 0)
                    {
                        return false;
                    }

                    int remaining = stack.Collectible.GetRemainingDurability(stack);
                    if (remaining <= 0)
                    {
                        return false;
                    }

                    if (amount >= remaining)
                    {
                        transaction.SetItem(target, null);
                    }
                    else
                    {
                        stack.Collectible.SetDurability(stack, remaining - amount);
                        transaction.SetItem(target, stack);
                    }

                    return true;
                });
            });

            actions.Register("attributeslib:replace-item", parameters => ItemOutput(parameters, false));
            actions.Register("attributeslib:give-item", parameters => ItemOutput(parameters, true));
            actions.Register("attributeslib:play-sound", parameters =>
            {
                ActionParameters.Fields(parameters, "code");
                string code = ActionParameters.String(parameters, "code");
                if (!code.Contains(':'))
                {
                    throw new ArgumentException("Sound requires an explicit domain.");
                }

                AssetLocation sound = new(code);
                return AttributeInteractionAction.Staged(transaction =>
                {
                    if (transaction.Context.Actor is not { } actor || actor.World is not { } world)
                    {
                        return false;
                    }

                    transaction.AfterCommit(() => world.PlaySoundAt(sound, actor, null, true, 16f, 1f));
                    return true;
                });
            });

            AttributeInteractionAction ItemOutput(JObject parameters, bool give)
            {
                ActionParameters.Fields(parameters, "target", "code", "type", "quantity");
                string target = ItemTarget(parameters);
                AssetLocation code = new(ActionParameters.String(parameters, "code"));
                string type = ActionParameters.String(parameters, "type");
                if (type is not ("item" or "block") || !parameters.Value<string>("code")!.Contains(':'))
                {
                    throw new ArgumentException("Replacement requires an explicit domain and type item/block.");
                }

                AttributeExpression? quantity = parameters["quantity"] is { } token ? AttributeExpression.Parse(token) : null;
                return AttributeInteractionAction.Staged(transaction =>
                {
                    IWorldAccessor? world = transaction.Context.Actor?.World;
                    ItemStack? original = transaction.GetItem(target);
                    if (world is null || (give ? original is not null : original is null))
                    {
                        return false;
                    }

                    CollectibleObject? replacement = type == "item" ? world.GetItem(code) : world.GetBlock(code);
                    if (replacement is null)
                    {
                        return false;
                    }

                    int amount = quantity is null ? original?.StackSize ?? 1 : PositiveInteger(transaction.Evaluate(quantity));
                    transaction.SetItem(target, new ItemStack(replacement, amount));
                    return true;
                });
            }

            actions.Register("attributeslib:sequence", parameters =>
            {
                ActionParameters.Fields(parameters, "actions");
                if (parameters["actions"] is not JArray list || list.Count is < 1 or > 64)
                {
                    throw new ArgumentException("A sequence requires 1–64 actions.");
                }

                List<System.Func<AttributeInteractionTransaction, bool>> steps = [];
                foreach (JToken token in list)
                {
                    if (token is not JObject child)
                    {
                        throw new ArgumentException("Expected an action object.");
                    }

                    ActionParameters.Fields(child, "action", "parameters");
                    string code = ActionParameters.String(child, "action");
                    JObject arguments = child["parameters"] is null ? [] : child["parameters"] as JObject ?? throw new ArgumentException("Expected parameters object.");
                    AttributeInteractionAction action = actions.Bind(code, arguments);
                    steps.Add(action.Prepare ?? throw new ArgumentException($"Action '{code}' does not support staged execution."));
                }

                return AttributeInteractionAction.Staged(transaction =>
                {
                    foreach (System.Func<AttributeInteractionTransaction, bool> step in steps)
                    {
                        if (!step(transaction))
                        {
                            return false;
                        }
                    }

                    return true;
                });
            });
        }

        private static string ItemTarget(JObject parameters)
        {
            string target = ActionParameters.String(parameters, "target");
            return target is not ("heldItem" or "targetItem")
                ? throw new ArgumentException("Transactional writes currently support heldItem and targetItem only.")
                : target;
        }

        private static IAttributeDefinition Definition(IAttributeRegistry registry, string code) => registry.TryGet(code, out IAttributeDefinition? definition) && definition is not null ? definition : throw new ArgumentException($"Unknown attribute '{code}'.");

        private static AttributeInteractionAction AttributeAction(JObject parameters, IAttributeRegistry registry, string mode)
        {
            if (mode == "remove")
            {
                ActionParameters.Fields(parameters, "target", "attribute");
            }
            else if (mode == "set")
            {
                ActionParameters.Fields(parameters, "target", "attribute", "value");
            }
            else
            {
                ActionParameters.Fields(parameters, "target", "attribute", "operation", "value");
            }

            string target = ItemTarget(parameters);
            string code = ActionParameters.String(parameters, "attribute");
            JToken? value = mode == "remove" ? null : ActionParameters.Required(parameters, "value");
            string? operation = mode == "modify" ? ActionParameters.String(parameters, "operation") : null;
            if (operation is not null and not ("add" or "subtract" or "multiply" or "min" or "max" or "divide"))
            {
                throw new ArgumentException("Unknown attribute modification operation.");
            }

            AttributeExpression? expression = value?.Type is JTokenType.Integer or JTokenType.Float or JTokenType.Object ? AttributeExpression.Parse(value) : null;
            return mode == "modify" && expression is null || mode == "set" && expression is null && value?.Type is not (JTokenType.Boolean or JTokenType.String)
                ? throw new ArgumentException("Invalid attribute operand.")
                : AttributeInteractionAction.Staged(transaction =>
            {
                IAttributeDefinition definition = Definition(registry, code);
                IAttributeStore store = transaction.EditItemAttributes(target);
                if ((store.Target & definition.Targets) == 0)
                {
                    return false;
                }

                if (mode == "remove")
                {
                    store.Remove(code);
                    return true;
                }

                if (expression is null)
                {
                    return Write(store, definition, value is JValue literal ? literal.Value : null);
                }

                decimal number = transaction.Evaluate(expression);
                if (operation is not null)
                {
                    decimal current = AttributeExpression.Number(definition.ReadRequirementValue(store, true));
                    number = operation switch
                    {
                        "add" => current + number,
                        "subtract" => current - number,
                        "multiply" => current * number,
                        "divide" => current / number,
                        "min" => Math.Min(current, number),
                        "max" => Math.Max(current, number),
                        _ => throw new InvalidOperationException()
                    };
                }

                object converted = definition.ValueType == typeof(int) && decimal.Truncate(number) == number ? checked((int)number) :
                    definition.ValueType == typeof(long) && decimal.Truncate(number) == number ? checked((long)number) :
                    definition.ValueType == typeof(float) ? (float)number :
                    definition.ValueType == typeof(double) ? (double)number : number;
                return Write(store, definition, converted);
            });
        }

        private static int PositiveInteger(decimal value)
        {
            return value <= 0 || value != decimal.Truncate(value)
                ? throw new ArgumentException("Quantity must be a positive integer.")
                : checked((int)value);
        }

        private static bool Write(IAttributeStore store, IAttributeDefinition definition, object? value)
        {
            if ((store.Target & definition.Targets) == 0 || !definition.IsValid(value))
            {
                return false;
            }

            switch (definition)
            {
                case AttributeDefinition<int> integer when value is int number: store.Set(integer, number); break;
                case AttributeDefinition<long> integer when value is long number: store.Set(integer, number); break;
                case AttributeDefinition<float> floating when value is float number && float.IsFinite(number): store.Set(floating, number); break;
                case AttributeDefinition<double> floating when value is double number && double.IsFinite(number): store.Set(floating, number); break;
                case AttributeDefinition<decimal> floating when value is decimal number: store.Set(floating, number); break;
                case AttributeDefinition<bool> boolean when value is bool flag: store.Set(boolean, flag); break;
                case AttributeDefinition<string> text when value is string content: store.Set(text, content); break;
                default: return false;
            }

            return true;
        }
    }
}




