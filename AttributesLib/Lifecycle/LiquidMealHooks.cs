using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using AttributesLib.Stacking;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace AttributesLib.Lifecycle
{
    internal static class LiquidMealHooks
    {
        private const string Root = AttributeStackingPlan.RootKey;

        internal static bool SameMetadata(ItemStack first, ItemStack second)
        {
            return AttributeStackingService.SamePayload(first.Attributes[Root], second.Attributes[Root]);
        }

        private static bool IsSameLiquid(ItemStack destination, IWorldAccessor world,
            ItemStack source, string[] ignored)
        {
            if (SameMetadata(destination, source))
            {
                return destination.Equals(world, source, ignored);
            }

            if (!GameHooks.TryGet(world, out AttributesAPI? attributes) || attributes is null ||
                destination.Class != source.Class || destination.Id != source.Id)
            {
                return false;
            }

            // Only the subsequent, exact-quantity check may permit a differing payload.
            return destination.Equals(world, source, WithIgnoredRoot(ignored));
        }

        private static string[] WithIgnoredRoot(string[] ignored)
        {
            return ignored.Contains(Root, StringComparer.Ordinal) ? ignored : [.. ignored, Root];
        }

        private static bool CheckLiquid(ItemStack destination, IWorldAccessor world,
            ItemStack source, string[] ignored, int moved, out AttributeStackingPlan? plan)
        {
            plan = null;
            if (SameMetadata(destination, source))
            {
                return destination.Equals(world, source, ignored);
            }

            if (moved <= 0 || !GameHooks.TryGet(world, out AttributesAPI? attributes) || attributes is null ||
                !attributes.Stacking.TryPlan(destination, source, moved, out plan) || plan is null)
            {
                return false;
            }

            return destination.Equals(world, source, WithIgnoredRoot(ignored));
        }

        private static bool CommitLiquid(ItemStack destination, int quantity, AttributeStackingPlan? plan)
        {
            // Vanilla has completed its transition-state checks. Apply metadata immediately
            // before the quantity changes and before the native inventory dirty notification.
            try
            {
                plan?.ApplyTo(destination);
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            destination.StackSize = quantity;
            return true;
        }

        [HarmonyPatch]
        internal static class LiquidPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BlockLiquidContainerBase), nameof(BlockLiquidContainerBase.TryPutLiquid), [typeof(ItemStack), typeof(ItemStack), typeof(float)]);
                yield return AccessTools.Method(typeof(BlockLiquidContainerBase), nameof(BlockLiquidContainerBase.TryPutLiquid), [typeof(BlockPos), typeof(ItemStack), typeof(float)]);
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                ILGenerator generator, MethodBase original)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo equals = AccessTools.Method(typeof(ItemStack), nameof(ItemStack.Equals), [typeof(IWorldAccessor), typeof(ItemStack), typeof(string[])]);
                MethodInfo setter = AccessTools.PropertySetter(typeof(ItemStack), nameof(ItemStack.StackSize));
                int[] comparisons = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(equals)).Select(pair => pair.index)];
                int[] setters = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(setter)).Select(pair => pair.index)];
                if (comparisons.Length != 2 || setters.Length != 2 || setters[0] <= comparisons[1])
                {
                    throw new InvalidOperationException("Unexpected liquid merge paths.");
                }

                int movedLocal = original.GetParameters()[0].ParameterType == typeof(ItemStack) ? 7 : 6;
                LocalBuilder plan = generator.DeclareLocal(typeof(AttributeStackingPlan));
                ReplaceCall(code, setters[0], nameof(CommitLiquid), [new(OpCodes.Ldloc, plan)]);
                int continuationIndex = setters[0] + 2;
                Label continuation = generator.DefineLabel();
                code[continuationIndex].labels.Add(continuation);
                code.InsertRange(continuationIndex,
                [
                    new(OpCodes.Brtrue, continuation),
                    new(OpCodes.Ldc_I4_0),
                    new(OpCodes.Ret)
                ]);
                ReplaceCall(code, comparisons[1], nameof(CheckLiquid), [new(OpCodes.Ldloc_S, (byte)movedLocal), new(OpCodes.Ldloca, plan)]);
                ReplaceCall(code, comparisons[0], nameof(IsSameLiquid), []);
                return code;
            }
        }

        // Meal ingredient stacks encode amounts per serving, not the total contents of the vessel. Keep differing profiles separate rather than using item counts.
        private static bool SameMealIngredient(ItemStack first, IWorldAccessor world,
            ItemStack second, string[] ignored)
        {
            return SameMetadata(first, second) && first.Equals(world, second, ignored);
        }

        [HarmonyPatch]
        internal static class MealServingPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BlockCookedContainerBase), "ServeIntoStack");
                yield return AccessTools.Method(typeof(BlockCookedContainerBase), "tryMergeServingsIntoBE");
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo equals = AccessTools.Method(typeof(ItemStack), nameof(ItemStack.Equals), [typeof(IWorldAccessor), typeof(ItemStack), typeof(string[])]);
                int[] comparisons = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(equals)).Select(pair => pair.index)];
                if (comparisons.Length != 1)
                {
                    throw new InvalidOperationException("Unexpected meal serving comparisons.");
                }

                ReplaceCall(code, comparisons[0], nameof(SameMealIngredient), []);
                return code;
            }
        }

        private static void ReplaceCall(List<CodeInstruction> code, int index, string method,
            IReadOnlyList<CodeInstruction> prefix)
        {
            CodeInstruction original = code[index];
            if (prefix.Count > 0)
            {
                prefix[0].labels.AddRange(original.labels);
                original.labels.Clear();
                prefix[0].blocks.AddRange(original.blocks);
                original.blocks.Clear();
            }

            original.opcode = OpCodes.Call;
            original.operand = AccessTools.Method(typeof(LiquidMealHooks), method);
            code.InsertRange(index, prefix);
        }
    }
}

