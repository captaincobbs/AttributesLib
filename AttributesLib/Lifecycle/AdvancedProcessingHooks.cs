using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using AttributesLib.Definitions;
using AttributesLib.Processing;
using AttributesLib.Transfers;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AttributesLib.Lifecycle
{
    internal static class AdvancedProcessingHooks
    {
        private static void Apply(ICoreAPI? api, string code, IReadOnlyList<ProcessingInput> inputs, ItemStack? output)
        {
            if (api?.Side != EnumAppSide.Server || output is null || inputs.Count == 0 ||
                !GameHooks.TryGet(api, out AttributesAPI? attributes) || attributes is null ||
                !attributes.Registry.Definitions.Any(definition =>
                    (definition.Targets & AttributeTarget.ItemStack) != 0 &&
                    definition.GetTransferPolicy(AttributeTransferKind.Processing) != AttributeTransferPolicy.Discard))
            {
                return;
            }

            try
            {
                attributes.Processing.Apply(new(code, inputs, output));
            }
            catch (Exception exception)
            {
                api.Logger.Warning($"AttributesLib: {code} transfer failed: {exception.Message}");
            }
        }

        // Vanilla retains at most one partially consumed input; all other slots are replaced.
        internal static List<ProcessingInput> BarrelInputs(
            IReadOnlyList<(ItemSlot Slot, BarrelRecipeIngredient Ingredient)> pairs, int outputQuantity, int batchOutput)
        {
            List<ProcessingInput> inputs = [];
            int[] quantities = BarrelConsumption.Calculate([.. pairs.Select(pair => (pair.Slot.Itemstack?.StackSize ?? 0, pair.Ingredient.ConsumeQuantity))], outputQuantity, batchOutput);
            if (quantities.Length != pairs.Count)
            {
                return inputs;
            }

            for (int index = 0; index < pairs.Count; index++)
            {
                if (quantities[index] > 0 && pairs[index].Slot.Itemstack is ItemStack stack)
                {
                    inputs.Add(new(stack, quantities[index]));
                }
            }

            return inputs;
        }

        [HarmonyPatch(typeof(BarrelRecipe), nameof(BarrelRecipe.TryCraftNow))]
        internal static class BarrelPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo setter = AccessTools.PropertySetter(typeof(ItemStack), nameof(ItemStack.StackSize));
                int[] matches = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(setter)).Select(pair => pair.index)];
                if (matches.Length != 2)
                {
                    throw new InvalidOperationException("Unexpected barrel recipe quantity paths.");
                }

                // The output has just received the final quantity; input slots are still intact.
                code.InsertRange(matches[0] + 1,
                [
                    new(OpCodes.Ldarg_1),
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Ldloc_0),
                    new(OpCodes.Ldloc_2),
                    new(OpCodes.Call, AccessTools.Method(typeof(AdvancedProcessingHooks), nameof(PrepareBarrel)))
                ]);
                return code;
            }
        }

        private static void PrepareBarrel(ICoreAPI api, BarrelRecipe recipe,
            List<(ItemSlot Slot, BarrelRecipeIngredient Ingredient)> pairs, ItemStack output)
        {
            try
            {
                if (recipe.Output is not null)
                {
                    Apply(api, "game:barrel", BarrelInputs(pairs, output.StackSize, recipe.Output.StackSize), output);
                }
            }
            catch (Exception exception)
            {
                api.Logger.Warning($"AttributesLib: barrel input calculation failed: {exception.Message}");
            }
        }

        [HarmonyPatch(typeof(BlockCookingContainer), nameof(BlockCookingContainer.DoSmelt))]
        internal static class CookingPotPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo clone = AccessTools.Method(typeof(ItemStack), nameof(ItemStack.Clone));
                int[] matches = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(clone)).Select(pair => pair.index)];
                if (matches.Length != 2)
                {
                    throw new InvalidOperationException("Unexpected cooking pot output paths.");
                }

                // Second clone replaces an individual ingredient in a meal, after normalizing serving quantity.
                code.InsertRange(matches[1] + 1,
                [
                    new(OpCodes.Dup),
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Ldloc_0),
                    new(OpCodes.Ldloc_S, (byte)7),
                    new(OpCodes.Call, AccessTools.Method(typeof(AdvancedProcessingHooks), nameof(PrepareMealIngredient)))
                ]);
                // Direct product is sized before it replaces the source array.
                MethodInfo sizeSetter = AccessTools.PropertySetter(typeof(ItemStack), nameof(ItemStack.StackSize));
                int[] sizeSetters = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(sizeSetter)).Select(pair => pair.index)];
                if (sizeSetters.Length != 2)
                {
                    throw new InvalidOperationException("Unexpected cooking pot quantity paths.");
                }
                code.InsertRange(sizeSetters[0] + 1,
                [
                    new(OpCodes.Ldloc_S, (byte)6),
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Ldloc_0),
                    new(OpCodes.Call, AccessTools.Method(typeof(AdvancedProcessingHooks), nameof(PrepareCookedProduct)))
                ]);
                return code;
            }
        }

        private static readonly System.Reflection.FieldInfo collectibleApi = AccessTools.Field(typeof(CollectibleObject), "api");
        private static ICoreAPI? GetApi(BlockCookingContainer pot)
        {
            return collectibleApi.GetValue(pot) as ICoreAPI;
        }

        private static void PrepareCookedProduct(ItemStack output, BlockCookingContainer pot, ItemStack[] inputs)
        {
            Apply(GetApi(pot), "game:cooking-pot", [.. inputs.Where(stack => stack is not null && stack.StackSize > 0).Select(stack => new ProcessingInput(stack, stack.StackSize))], output);
        }

        private static void PrepareMealIngredient(ItemStack output, BlockCookingContainer pot, ItemStack[] inputs, int index)
        {
            if (index >= 0 && index < inputs.Length && inputs[index] is { StackSize: > 0 } source)
            {
                Apply(GetApi(pot), "game:cooking-pot", [new(source, source.StackSize)], output);
            }
        }
    }
}



