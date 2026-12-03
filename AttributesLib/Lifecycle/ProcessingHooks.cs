using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using AttributesLib.Definitions;
using AttributesLib.Stacking;
using AttributesLib.Transfers;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AttributesLib.Lifecycle
{
    internal static class ProcessingHooks
    {
        private static bool HasPolicies(AttributesAPI attributes)
        {
            return attributes.Registry.Definitions.Any(definition =>
                (definition.Targets & AttributeTarget.ItemStack) != 0 &&
                definition.GetTransferPolicy(AttributeTransferKind.Processing) != AttributeTransferPolicy.Discard);
        }

        private static bool TryGet(IWorldAccessor? world, out AttributesAPI? attributes)
        {
            attributes = null;
            return world?.Side == EnumAppSide.Server &&
                GameHooks.TryGet(world, out attributes) && attributes is not null && HasPolicies(attributes);
        }

        private static void Apply(IWorldAccessor? world, string code, ItemStack? source, int quantity, ItemStack product)
        {
            if (source is null || quantity <= 0 || quantity > source.StackSize ||
                !TryGet(world, out AttributesAPI? attributes) || attributes is null)
            {
                return;
            }

            try
            {
                attributes.Processing.Apply(new(code, [new(source, quantity)], product));
            }
            catch (Exception exception)
            {
                world!.Logger.Warning($"AttributesLib: {code} transfer failed: {exception.Message}");
            }
        }

        // Base smelting consumes the input even when its output merge fails, do not start an attributed batch against a nonempty output slot
        private static bool RequiresEmptyOutput(CollectibleObject collectible, IWorldAccessor world,
            ItemStack? input, ItemStack? output)
        {
            if (input is null || output is null || !TryGet(world, out AttributesAPI? attributes) || attributes is null)
            {
                return false;
            }

            if (!AttributeStackingService.HasData(input) && !AttributeStackingService.HasData(output) && (input.Collectible?.Attributes?.Token is not Newtonsoft.Json.Linq.JObject propertiesObject || propertiesObject["attributeslib"] is null) && !attributes.Registry.Definitions.Any(definition => (definition.Targets & AttributeTarget.ItemStack) != 0 && definition.GetTransferPolicy(AttributeTransferKind.Processing) == AttributeTransferPolicy.Custom))
            {
                return false;
            }

            try
            {
                CombustibleProperties? properties = collectible.GetCombustibleProperties(world, input, null);
                ItemStack? template = properties?.SmeltedStack?.ResolvedItemstack;
                if (template is null || properties!.SmeltedRatio <= 0 || properties.SmeltedRatio > input.StackSize)
                {
                    return false;
                }

                ItemStack product = template.Clone();
                attributes.Processing.Apply(new("game:smelting", [new(input, properties.SmeltedRatio)], product));
                return !AttributeStackingService.SamePayload(product.Attributes[AttributeStackingPlan.ROOT_KEY], template.Attributes[AttributeStackingPlan.ROOT_KEY]) || !AttributeStackingService.SamePayload(output.Attributes[AttributeStackingPlan.ROOT_KEY], product.Attributes[AttributeStackingPlan.ROOT_KEY]);
            }
            catch (Exception exception)
            {
                world.Logger.Warning($"AttributesLib: smelting compatibility check failed: {exception.Message}");
                return true;
            }
        }

        [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.CanSmelt))]
        internal static class SmeltCompatibilityPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(CollectibleObject __instance, IWorldAccessor __0, ItemStack __2, ItemStack? __3, ref bool __result)
            {
                if (__result && RequiresEmptyOutput(__instance, __0, __2, __3))
                {
                    __result = false;
                }
            }
        }

        [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.DoSmelt))]
        internal static class SmeltingPatch
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static bool Prefix(CollectibleObject __instance, IWorldAccessor __0, ItemSlot __2, ItemSlot __3) => !RequiresEmptyOutput(__instance, __0, __2?.Itemstack, __3?.Itemstack);

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo clone = AccessTools.Method(typeof(ItemStack), nameof(ItemStack.Clone));
                int index = FindSingle(code, instruction => instruction.Calls(clone));
                code.InsertRange(index + 1,
                [
                    new(OpCodes.Dup),
                    new(OpCodes.Ldarg_1),
                    new(OpCodes.Ldarg_3),
                    new(OpCodes.Ldloc_0),
                    new(OpCodes.Call, AccessTools.Method(typeof(ProcessingHooks), nameof(PrepareSmelted)))
                ]);
                return code;
            }
        }

        private static void PrepareSmelted(ItemStack product, IWorldAccessor world, ItemSlot input,
            CombustibleProperties properties) => Apply(world, "game:smelting", input.Itemstack, properties.SmeltedRatio, product);

        [HarmonyPatch(typeof(BlockEntityQuern), "grindInput")]
        internal static class QuernPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo clone = AccessTools.Method(typeof(ItemStack), nameof(ItemStack.Clone));
                int index = FindSingle(code, instruction => instruction.Calls(clone));
                code.InsertRange(index + 1,
                [
                    new(OpCodes.Dup),
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Call, AccessTools.Method(typeof(ProcessingHooks), nameof(PrepareGround)))
                ]);

                MethodInfo quantity = AccessTools.Method(typeof(CollectibleObject), nameof(CollectibleObject.GetMergableQuantity));
                int query = FindSingle(code, instruction => instruction.Calls(quantity));
                code[query].opcode = OpCodes.Call;
                code[query].operand = AccessTools.Method(typeof(ProcessingHooks), nameof(CheckQuernQuantity));
                return code;
            }
        }

        private static void PrepareGround(ItemStack product, BlockEntityQuern quern) => Apply(quern.Api?.World, "game:quern", quern.InputSlot?.Itemstack, 1, product);

        private static int CheckQuernQuantity(CollectibleObject collectible, ItemStack destination,
            ItemStack product, EnumMergePriority priority)
        {
            int quantity = collectible.GetMergableQuantity(destination, product, priority);
            if (AttributeStackingService.HasData(destination) || AttributeStackingService.HasData(product))
            {
                if (!AttributeStackingService.SamePayload(destination.Attributes[AttributeStackingPlan.ROOT_KEY],
                    product.Attributes[AttributeStackingPlan.ROOT_KEY]) || quantity < product.StackSize)
                {
                    return 0;
                }
            }

            return quantity;
        }

        [HarmonyPatch(typeof(BlockEntityOven), "IncrementallyBake")]
        internal static class OvenPatch
        {
            [SuppressMessage("CodeQuality", "IDE0051")]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo setter = AccessTools.PropertySetter(typeof(ItemSlot), nameof(ItemSlot.Itemstack));
                int[] setters = [.. code.Select((instruction, index) => (instruction, index)).Where(pair => pair.instruction.Calls(setter)).Select(pair => pair.index)];
                if (setters.Length != 2)
                {
                    throw new InvalidOperationException("Unexpected oven output paths.");
                }

                // First setter is the direct baking result; second already goes through DoSmelt.
                int index = setters[0];
                CodeInstruction load = new(OpCodes.Ldarg_0);
                load.labels.AddRange(code[index].labels);
                code[index].labels.Clear();
                load.blocks.AddRange(code[index].blocks);
                code[index].blocks.Clear();
                code[index].opcode = OpCodes.Call;
                code[index].operand = AccessTools.Method(typeof(ProcessingHooks), nameof(SetBakedStack));
                code.Insert(index, load);
                return code;
            }
        }

        private static void SetBakedStack(ItemSlot slot, ItemStack product, BlockEntityOven oven)
        {
            ItemStack? source = slot.Itemstack;
            Apply(oven.Api?.World, "game:oven", source, source?.StackSize ?? 0, product);
            slot.Itemstack = product;
        }

        private static int FindSingle(List<CodeInstruction> code, System.Func<CodeInstruction, bool> predicate)
        {
            int[] matches = [.. code.Select((instruction, index) => (instruction, index))
                .Where(pair => predicate(pair.instruction)).Select(pair => pair.index)];
            return matches.Length != 1 ? throw new InvalidOperationException("Processing hook signature changed.") : matches[0];
        }
    }
}


