using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using AttributesLib.Definitions;
using AttributesLib.Transfers;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AttributesLib.Lifecycle
{
    internal static class FiringHooks
    {
        private static void Transfer(BlockEntity entity, string process, ItemStack? source, int consumed, ItemStack? output)
        {
            if (entity.Api?.Side != EnumAppSide.Server || source is null || output is null || output.StackSize <= 0 || consumed <= 0 || consumed > source.StackSize || !GameHooks.TryGet(entity.Api, out AttributesAPI? attributes) || attributes is null || !attributes.Registry.Definitions.Any(definition => (definition.Targets & AttributeTarget.ItemStack) != 0 && definition.GetTransferPolicy(AttributeTransferKind.Processing) != AttributeTransferPolicy.Discard))
            {
                return;
            }

            try
            {
                attributes.Processing.Apply(new(process, [new(source, consumed)], output));
            }
            catch (Exception exception)
            {
                entity.Api.Logger.Warning($"AttributesLib: {process} transfer failed: {exception.Message}");
            }
        }

        [HarmonyPatch(typeof(BlockEntityPitKiln), "OnFired")]
        internal static class PitKilnPatch
        {
            [SuppressMessage("CodeQuality", "IDE0051")]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                int[] setters = FindQuantitySetters(code);
                if (setters.Length != 1)
                {
                    throw new InvalidOperationException("Unexpected pit kiln quantity paths.");
                }

                code.InsertRange(setters[0] + 1,
                [
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Ldloc_2),
                    new(OpCodes.Ldloc_1),
                    new(OpCodes.Call, AccessTools.Method(typeof(FiringHooks), nameof(PreparePitProduct)))
                ]);
                return code;
            }
        }

        private static void PreparePitProduct(BlockEntityPitKiln kiln, ItemStack source, ItemSlot slot) => Transfer(kiln, "game:pit-kiln", source, source.StackSize, slot.Itemstack);

        [HarmonyPatch(typeof(BlockEntityBeeHiveKiln), "ConvertItemToBurned")]
        internal static class BeehiveKilnPatch
        {
            [SuppressMessage("CodeQuality", "IDE0051")]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                int[] setters = FindQuantitySetters(code);
                if (setters.Length != 2)
                {
                    throw new InvalidOperationException("Unexpected beehive kiln quantity paths.");
                }

                // Both the door-dependent product and the regular fired product are sized here.
                foreach (int index in setters.Reverse())
                {
                    code.InsertRange(index + 1,
                    [
                        new(OpCodes.Ldarg_0),
                        new(OpCodes.Ldloc_0),
                        new(OpCodes.Ldarg_2),
                        new(OpCodes.Call, AccessTools.Method(typeof(FiringHooks), nameof(PrepareBeehiveProduct)))
                    ]);
                }

                return code;
            }
        }

        private static void PrepareBeehiveProduct(BlockEntityBeeHiveKiln kiln, ItemStack source, ItemSlot slot) => Transfer(kiln, "game:beehive-kiln", source, source.StackSize, slot.Itemstack);

        private static readonly MethodInfo _oreGetter = AccessTools.PropertyGetter(typeof(BlockEntityBloomery), "OreStack");
        private static readonly MethodInfo _outputGetter = AccessTools.PropertyGetter(typeof(BlockEntityBloomery), "OutStack");

        [HarmonyPatch(typeof(BlockEntityBloomery), "DoSmelt")]
        internal static class BloomeryPatch
        {
            [SuppressMessage("CodeQuality", "IDE0051")]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = [.. instructions];
                MethodInfo temperature = AccessTools.Method(typeof(CollectibleObject), nameof(CollectibleObject.SetTemperature), [typeof(IWorldAccessor), typeof(ItemStack), typeof(float), typeof(bool)]);
                int[] matches = [.. code.Select((instruction, index) => (instruction, index))
                    .Where(pair => pair.instruction.Calls(temperature)).Select(pair => pair.index)];
                if (matches.Length != 1 || FindQuantitySetters(code).Length != 3)
                {
                    throw new InvalidOperationException("Unexpected bloomery output paths.");
                }

                // Both native branches have constructed the product and its units; ore still exists.
                code.InsertRange(matches[0] + 1,
                [
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Ldloc_1),
                    new(OpCodes.Ldloc_0),
                    new(OpCodes.Call, AccessTools.Method(typeof(FiringHooks), nameof(PrepareBloom)))
                ]);
                return code;
            }
        }

        private static void PrepareBloom(BlockEntityBloomery bloomery, int batches, CombustibleProperties properties)
        {
            if (bloomery.Api?.Side != EnumAppSide.Server)
            {
                return;
            }

            try
            {
                ItemStack? ore = _oreGetter.Invoke(bloomery, null) as ItemStack;
                ItemStack? output = _outputGetter.Invoke(bloomery, null) as ItemStack;
                int consumed = ConsumedOre(batches, properties.SmeltedRatio, ore?.StackSize ?? 0);
                Transfer(bloomery, "game:bloomery", ore, consumed, output);
            }
            catch (Exception exception)
            {
                bloomery.Api.Logger.Warning($"AttributesLib: bloomery preparation failed: {exception.Message}");
            }
        }

        internal static int ConsumedOre(int batches, int ratio, int available)
        {
            long total = (long)batches * ratio;
            return batches > 0 && ratio > 0 && total <= available ? (int)total : 0;
        }

        private static int[] FindQuantitySetters(List<CodeInstruction> code)
        {
            MethodInfo setter = AccessTools.PropertySetter(typeof(ItemStack), nameof(ItemStack.StackSize));
            return [.. code.Select((instruction, index) => (instruction, index))
                .Where(pair => pair.instruction.Calls(setter)).Select(pair => pair.index)];
        }
    }
}
