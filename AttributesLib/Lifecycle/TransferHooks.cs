using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;

using AttributesLib.API;
using AttributesLib.Behaviors;
using AttributesLib.Definitions;
using AttributesLib.Stacking;
using AttributesLib.Storage;
using AttributesLib.Transfers;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace AttributesLib.Lifecycle
{
    internal static class TransferHooks
    {
        private static bool HasPolicy(AttributesAPI attributes, AttributeTarget source, AttributeTarget destination, AttributeTransferKind kind) => attributes.Registry.Definitions.Any(definition => definition.GetTransferPolicy(kind) != AttributeTransferPolicy.Discard && (definition.Targets & source) != 0 && (definition.Targets & destination) != 0);

        private static void TransferToItem(AttributesAPI attributes, IReadOnlyList<AttributeTransferInput> inputs, ItemStack destination, AttributeTransferKind kind)
        {
            ItemStack copy = destination.Clone();
            attributes.Transfers.TransferAll(new(inputs, attributes.GetStore(copy), kind));
            if (copy.Attributes[AttributeStackingPlan.ROOT_KEY] is { } root)
            {
                destination.Attributes[AttributeStackingPlan.ROOT_KEY] = root.Clone();
            }
        }

        [HarmonyPatch(typeof(Block), nameof(Block.OnBlockPlaced))]
        internal static class PlacementPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(Block __instance, IWorldAccessor __0, BlockPos __1, ItemStack? __2)
            {
                if (__0.Side != EnumAppSide.Server || __2 is null || __1 is null || !GameHooks.TryGet(__0, out AttributesAPI? attributes) || attributes is null || __0.BlockAccessor.GetBlock(__1).BlockId != __instance.BlockId || !HasPolicy(attributes, AttributeTarget.ItemStack, AttributeTarget.Block | AttributeTarget.BlockEntity, AttributeTransferKind.Placement))
                {
                    return;
                }

                try
                {
                    IAttributeStore source = attributes.GetStore(__2);
                    BlockEntity? entity = __0.BlockAccessor.GetBlockEntity(__1);
                    IAttributeStore? entityStore = entity?.GetBehavior<BlockEntityAttributeBehavior>() is not null ? attributes.GetStore(entity) : null;
                    IAttributeStore? blockStore = null;
                    foreach (IAttributeDefinition definition in attributes.Registry.Definitions)
                    {
                        if (definition.GetTransferPolicy(AttributeTransferKind.Placement) == AttributeTransferPolicy.Discard ||
                            (definition.Targets & AttributeTarget.ItemStack) == 0)
                        {
                            continue;
                        }

                        IAttributeStore? destination = null;
                        if (entityStore is not null && (definition.Targets & AttributeTarget.BlockEntity) != 0)
                        {
                            destination = entityStore;
                        }
                        else if ((definition.Targets & AttributeTarget.Block) != 0)
                        {
                            destination = blockStore ??= attributes.GetStore(__1);
                        }

                        if (destination is not null)
                        {
                            definition.TransferTo(attributes.Transfers, new([new(source)], destination, AttributeTransferKind.Placement));
                        }
                    }
                }
                catch (Exception exception)
                {
                    __0.Logger.Warning($"AttributesLib: placement transfer failed at {__1}: {exception.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Block), nameof(Block.OnBlockRemoved))]
        internal static class RemovalPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(IWorldAccessor __0, BlockPos __1)
            {
                if (__0.Side != EnumAppSide.Server || __1 is null || !GameHooks.TryGet(__0, out AttributesAPI? attributes) || attributes is null)
                {
                    return;
                }

                try
                {
                    if (__0.BlockAccessor.GetChunkAtBlockPos(__1)?.GetModdata(ChunkAttributeStorage.STORAGE_KEY) is not null)
                    {
                        attributes.ClearBlockAttributes(__1);
                    }
                }
                catch (Exception exception)
                {
                    __0.Logger.Warning($"AttributesLib: removal cleanup failed at {__1}: {exception.Message}");
                }
            }
        }

        [ThreadStatic] private static BreakScope? _breaking;

        internal sealed record BreakScope(AttributesAPI Attributes, IWorldAccessor World, BlockPos Position,
            int BlockId, IReadOnlyList<AttributeTransferInput> Inputs);

        [HarmonyPatch]
        internal static class BreakScopePatch
        {
            [SuppressMessage("CodeQuality", "IDE0051")]
            private static MethodBase TargetMethod() => AccessTools.Method(typeof(Block), "SpawnDropsAndRemoveBlock");

            [SuppressMessage("CodeQuality", "IDE0051")]
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(Block __instance, IWorldAccessor __0, BlockPos __1, out BreakScope? __state)
            {
                __state = _breaking;
                _breaking = null;
                if (__0.Side != EnumAppSide.Server || __1 is null || !GameHooks.TryGet(__0, out AttributesAPI? attributes) || attributes is null || !HasPolicy(attributes, AttributeTarget.Block | AttributeTarget.BlockEntity, AttributeTarget.ItemStack, AttributeTransferKind.Breaking))
                {
                    return;
                }

                try
                {
                    List<AttributeTransferInput> inputs = [];
                    if (HasPolicy(attributes, AttributeTarget.Block, AttributeTarget.ItemStack, AttributeTransferKind.Breaking))
                    {
                        inputs.Add(new(attributes.GetStore(__1)));
                    }

                    BlockEntity? entity = __0.BlockAccessor.GetBlockEntity(__1);
                    if (entity?.GetBehavior<BlockEntityAttributeBehavior>() is not null && HasPolicy(attributes, AttributeTarget.BlockEntity, AttributeTarget.ItemStack, AttributeTransferKind.Breaking))
                    {
                        inputs.Add(new(attributes.GetStore(entity)));
                    }

                    _breaking = new(attributes, __0, __1.Copy(), __instance.BlockId, inputs);
                }
                catch (Exception exception)
                {
                    __0.Logger.Warning($"AttributesLib: breaking transfer preparation failed at {__1}: {exception.Message}");
                }
            }

            [SuppressMessage("CodeQuality", "IDE0051")]
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static Exception? Finalizer(Exception? __exception, BreakScope? __state)
            {
                _breaking = __state;
                return __exception;
            }
        }

        [HarmonyPatch(typeof(Block), nameof(Block.GetDrops))]
        internal static class DropsPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(Block __instance, IWorldAccessor __0, BlockPos __1, ItemStack[]? __result)
            {
                if (_breaking is not { } scope || !ReferenceEquals(scope.World, __0) || __1 is null || !scope.Position.Equals(__1) || scope.BlockId != __instance.BlockId || __result is null || scope.Inputs.Count == 0)
                {
                    return;
                }

                try
                {
                    foreach (ItemStack drop in __result)
                    {
                        // Preserve qualities on recovered blocks, not unrelated secondary drops.
                        if (drop is not null && drop.Class == EnumItemClass.Block && drop.Id == scope.BlockId)
                        {
                            ItemStack copy = drop.Clone();
                            IAttributeStore destination = scope.Attributes.GetStore(copy);
                            foreach (IAttributeDefinition definition in scope.Attributes.Registry.Definitions)
                            {
                                if ((definition.Targets & AttributeTarget.ItemStack) == 0 ||
                                    definition.GetTransferPolicy(AttributeTransferKind.Breaking) == AttributeTransferPolicy.Discard)
                                {
                                    continue;
                                }

                                AttributeTransferInput? chosen = scope.Inputs
                                    .Where(input => (definition.Targets & input.Store.Target) != 0)
                                    .OrderByDescending(input => input.Store.Contains(definition.Code))
                                    .ThenByDescending(input => input.Store.Target == AttributeTarget.BlockEntity)
                                    .FirstOrDefault();
                                if (chosen is not null)
                                {
                                    definition.TransferTo(scope.Attributes.Transfers,
                                        new([chosen], destination, AttributeTransferKind.Breaking));
                                }
                            }

                            if (copy.Attributes[AttributeStackingPlan.ROOT_KEY] is { } root)
                            {
                                drop.Attributes[AttributeStackingPlan.ROOT_KEY] = root.Clone();
                            }
                        }
                    }
                }
                catch (Exception exception)
                {
                    __0.Logger.Warning($"AttributesLib: drop transfer failed at {__1}: {exception.Message}");
                }
            }
        }

        [HarmonyPatch]
        internal static class CraftingPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(CollectibleObject), nameof(CollectibleObject.OnCreatedByCrafting));
                yield return AccessTools.Method(typeof(Block), nameof(Block.OnCreatedByCrafting));
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(ICoreAPI ___api, ItemSlot[] __0, ItemSlot __1, IRecipeBase __2)
            {
                if (__1?.Itemstack is not ItemStack output || __2 is not GridRecipe recipe || __0 is null || !GameHooks.TryGet(___api, out AttributesAPI? attributes) || attributes is null || !HasPolicy(attributes, AttributeTarget.ItemStack, AttributeTarget.ItemStack, AttributeTransferKind.Crafting))
                {
                    return;
                }

                try
                {
                    if (TryGetCraftingInputs(recipe, __0, out List<(ItemStack Stack, int Quantity)>? weighted))
                    {
                        List<AttributeTransferInput> inputs = [];
                        foreach ((ItemStack Stack, int Quantity) input in weighted)
                        {
                            inputs.Add(new(attributes.GetStore(input.Stack), input.Quantity));
                        }
                        TransferToItem(attributes, inputs, output, AttributeTransferKind.Crafting);
                    }
                }
                catch (Exception exception)
                {
                    ___api.Logger.Warning($"AttributesLib: crafting transfer failed: {exception.Message}");
                }
            }
        }

        internal static bool TryGetCraftingInputs(GridRecipe recipe, ItemSlot[] slots,
            out List<(ItemStack Stack, int Quantity)> inputs)
        {
            inputs = [];
            if (recipe.ResolvedIngredients is null)
            {
                return false;
            }

            List<CraftingRecipeIngredient> ingredients = [.. recipe.ResolvedIngredients.OfType<CraftingRecipeIngredient>()];
            List<ItemStack> stacks = [.. slots.Select(slot => slot?.Itemstack).OfType<ItemStack>()];
            // Only one-to-one grid recipes. Do not guess weights for pooled shapeless ingredients.
            if (ingredients.Count != stacks.Count)
            {
                return false;
            }

            foreach (ItemStack stack in stacks)
            {
                CraftingRecipeIngredient[] matches = [.. ingredients.Where(ingredient => ingredient.SatisfiesAsIngredient(stack, true) && stack.Collectible.MatchesForCrafting(stack, recipe, ingredient))];
                if (matches.Length == 0)
                {
                    return false;
                }

                CraftingRecipeIngredient chosen = matches[0];
                if (matches.Any(ingredient => ingredient.StackSize != chosen.StackSize ||
                    ingredient.Consume != chosen.Consume || ingredient.IsTool != chosen.IsTool))
                {
                    return false;
                }

                ingredients.Remove(chosen);
                if (chosen.Consume && !chosen.IsTool)
                {
                    if (chosen.StackSize <= 0 || stack.StackSize < chosen.StackSize)
                    {
                        return false;
                    }

                    inputs.Add((stack, chosen.StackSize));
                }
            }

            return inputs.Count > 0 && ingredients.Count == 0;
        }
    }
}