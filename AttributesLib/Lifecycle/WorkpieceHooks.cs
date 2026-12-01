using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using AttributesLib.Definitions;
using AttributesLib.Processing;
using AttributesLib.Stacking;
using AttributesLib.Transfers;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace AttributesLib.Lifecycle
{
    internal static class WorkpieceHooks
    {
        private static bool TryGet(BlockEntity entity, out AttributesAPI? attributes)
        {
            attributes = null;
            return entity.Api?.Side == EnumAppSide.Server && GameHooks.TryGet(entity.Api, out attributes) && attributes is not null && attributes.Registry.Definitions.Any(definition => (definition.Targets & AttributeTarget.ItemStack) != 0 && definition.GetTransferPolicy(AttributeTransferKind.Processing) != AttributeTransferPolicy.Discard);
        }

        private static void Record(BlockEntity entity, string process, ItemStack? carrier, ItemStack? taken, bool resume = false)
        {
            if (carrier is null || taken is null || taken.StackSize <= 0 || !TryGet(entity, out AttributesAPI? attributes) || attributes is null)
            {
                return;
            }

            try
            {
                attributes.Workpieces.Record(process, carrier, taken, taken.StackSize, resume);
            }
            catch (Exception exception)
            {
                entity.Api.Logger.Warning($"AttributesLib: {process} contribution failed: {exception.Message}");
            }
        }

        private static void Finish(BlockEntity entity, string process, ItemStack? carrier, ItemStack output)
        {
            if (carrier is null || !TryGet(entity, out AttributesAPI? attributes) || attributes is null)
            {
                return;
            }

            try
            {
                attributes.Workpieces.Complete(process, entity.Api.World, carrier, output);
            }
            catch (Exception exception)
            {
                entity.Api.Logger.Warning($"AttributesLib: {process} completion failed: {exception.Message}");
            }
        }

        [HarmonyPatch(typeof(BlockEntityAnvil), "TryPut")]
        internal static class AnvilMaterialPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return AfterTakeOut(instructions, nameof(RecordAnvil));
            }
        }

        private static void RecordAnvil(ItemStack taken, BlockEntityAnvil anvil)
        {
            // Native ItemWorkItem.TryPlaceOn clones the resumed workpiece, including its ledger.
            Record(anvil, "game:smithing", anvil.WorkItemStack, taken, taken?.Collectible is ItemWorkItem);
        }

        [HarmonyPatch(typeof(BlockEntityClayForm), "PutClay")]
        internal static class ClayMaterialPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return AfterTakeOut(instructions, nameof(RecordClay));
            }
        }

        private static readonly FieldInfo clayWorkItem = AccessTools.Field(typeof(BlockEntityClayForm), "workItemStack");

        private static void RecordClay(ItemStack taken, BlockEntityClayForm clay)
        {
            // Keep the ledger off baseMaterial, which vanilla may refund on cancellation.
            Record(clay, "game:clayforming", clayWorkItem.GetValue(clay) as ItemStack, taken);
        }

        private static IEnumerable<CodeInstruction> AfterTakeOut(IEnumerable<CodeInstruction> instructions, string callback)
        {
            List<CodeInstruction> code = [.. instructions];
            int index = FindSingle(code, AccessTools.Method(typeof(ItemSlot), nameof(ItemSlot.TakeOut), [typeof(int)]));
            code.InsertRange(index + 1,
            [
                new(OpCodes.Dup),
                new(OpCodes.Ldarg_0),
                new(OpCodes.Call, AccessTools.Method(typeof(WorkpieceHooks), callback))
            ]);
            return code;
        }

        [HarmonyPatch(typeof(BlockEntityAnvil), "CheckIfFinished")]
        internal static class AnvilFinishPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                int index = FindSingle(code, AccessTools.Method(typeof(ItemStack), nameof(ItemStack.Clone)));
                code.InsertRange(index + 1,
                [
                    new(OpCodes.Dup),
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Call, AccessTools.Method(typeof(WorkpieceHooks), nameof(FinishAnvil)))
                ]);
                return code;
            }
        }

        private static void FinishAnvil(ItemStack output, BlockEntityAnvil anvil)
        {
            Finish(anvil, "game:smithing", anvil.WorkItemStack, output);
        }

        [HarmonyPatch(typeof(BlockEntityClayForm), "CheckIfFinished")]
        internal static class ClayFinishPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo clone = AccessTools.Method(typeof(ItemStack), nameof(ItemStack.Clone));
                int[] matches = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(clone)).Select(pair => pair.index)];
                if (matches.Length != 5)
                {
                    throw new InvalidOperationException("Unexpected clayforming output paths.");
                }

                // Vanilla clears workItemStack before constructing the result.
                LocalBuilder carrier = generator.DeclareLocal(typeof(ItemStack));
                code.InsertRange(matches[0] + 1,
                [
                    new(OpCodes.Dup),
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Ldloc, carrier),
                    new(OpCodes.Call, AccessTools.Method(typeof(WorkpieceHooks), nameof(FinishClay)))
                ]);
                code.InsertRange(0,
                [
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Ldfld, clayWorkItem),
                    new(OpCodes.Stloc, carrier)
                ]);
                return code;
            }
        }

        private static void FinishClay(ItemStack output, BlockEntityClayForm clay, ItemStack? carrier)
        {
            ItemStack? source = carrier;
            if (source is null || !source.Attributes.HasAttribute(WorkpieceService.StorageKey) && !AttributeStackingService.HasData(source))
            {
                source = clay.BaseMaterial ?? source;
            }

            Finish(clay, "game:clayforming", source, output);
        }

        [HarmonyPatch(typeof(BlockEntityKnappingSurface), "CheckIfFinished")]
        internal static class KnappingFinishPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo clone = AccessTools.Method(typeof(ItemStack), nameof(ItemStack.Clone));
                int[] clones = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(clone)).Select(pair => pair.index)];
                MethodInfo setBlock = AccessTools.Method(typeof(IBlockAccessor), nameof(IBlockAccessor.SetBlock), [typeof(int), typeof(BlockPos)]);
                int[] placements = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(setBlock)).Select(pair => pair.index)];
                if (clones.Length != 2 || placements.Length != 2)
                {
                    throw new InvalidOperationException("Unexpected knapping output paths.");
                }

                // The first placement is the recipe's block output; the second removes the surface.
                int placement = placements[0];
                MethodInfo withStack = AccessTools.Method(typeof(WorkpieceHooks), nameof(PlaceKnappedBlock));
                CodeInstruction load = new(OpCodes.Ldloc_0);
                load.labels.AddRange(code[placement].labels);
                code[placement].labels.Clear();
                load.blocks.AddRange(code[placement].blocks);
                code[placement].blocks.Clear();
                code[placement].opcode = OpCodes.Call;
                code[placement].operand = withStack;
                code.Insert(placement, load);

                code.InsertRange(clones[0] + 1,
                [
                    new(OpCodes.Dup),
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Call, AccessTools.Method(typeof(WorkpieceHooks), nameof(FinishKnapping)))
                ]);
                return code;
            }
        }

        private static void PlaceKnappedBlock(IBlockAccessor accessor, int id, BlockPos position, ItemStack output)
        {
            if (AttributeStackingService.HasData(output))
            {
                accessor.SetBlock(id, position, output);
            }
            else
            {
                accessor.SetBlock(id, position);
            }
        }

        private static void FinishKnapping(ItemStack output, BlockEntityKnappingSurface surface)
        {
            // Vanilla already saves the single actual material stack, so no separate ledger is required.
            Finish(surface, "game:knapping", surface.BaseMaterial, output);
        }

        private static int FindSingle(List<CodeInstruction> code, MethodInfo method)
        {
            int[] matches = [.. code.Select((instruction, index) => (instruction, index))
                .Where(pair => pair.instruction.Calls(method)).Select(pair => pair.index)];
            if (matches.Length != 1)
            {
                throw new InvalidOperationException("Unexpected workpiece lifecycle signature.");
            }

            return matches[0];
        }
    }
}


