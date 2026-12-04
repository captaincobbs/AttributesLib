using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.Lifecycle
{
    internal static class PotteryHeatHooks
    {
        [HarmonyPatch]
        internal static class HeatingPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BlockEntityFirepit), "heatInput");
                yield return AccessTools.DeclaredMethod(typeof(BlockEntityFirepit), "heatOutput");
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
            {
                List<CodeInstruction> body = [.. instructions];
                MethodInfo changeTemperature = AccessTools.DeclaredMethod(typeof(BlockEntityFirepit), "changeTemperature");
                RequireMatches(body.FindAll(instruction => instruction.Calls(changeTemperature)).Count, 1, "firepit container heating");
                int call = body.FindIndex(instruction => instruction.Calls(changeTemperature));
                MethodInfo getStack = AccessTools.PropertyGetter(typeof(BlockEntityFirepit), original.Name == "heatInput" ? "inputStack" : "outputStack");
                CodeInstruction loadFirepit = new(OpCodes.Ldarg_0);
                loadFirepit.labels.AddRange(body[call].labels);
                body[call].labels.Clear();
                body.InsertRange(call,
                [
                    loadFirepit,
                    new(OpCodes.Ldarg_0),
                    new(OpCodes.Call, getStack),
                    new(OpCodes.Call, AccessTools.Method(typeof(PotteryHeatHooks), nameof(ScaleHeatingStep)))
                ]);
                return body;
            }
        }

        private static float ScaleHeatingStep(float step, BlockEntityFirepit firepit, ItemStack? ceramic) => step * PotteryQualityHooks.GetHeatRate(firepit.Api, ceramic);

        [HarmonyPatch]
        internal static class FirepitProductPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BlockCookingContainer), nameof(BlockCookingContainer.DoSmelt));
                yield return AccessTools.DeclaredMethod(typeof(BlockSmeltingContainer), nameof(BlockSmeltingContainer.DoSmelt));
            }

            private static void Prefix(ItemSlot __2, ItemSlot __3, out (ItemStack? Input, ItemStack? Output) __state) => __state = (__2.Itemstack, __3.Itemstack);

            private static void Postfix(IWorldAccessor __0, ItemSlot __2, ItemSlot __3, (ItemStack? Input, ItemStack? Output) __state)
            {
                if (!ReferenceEquals(__3.Itemstack, __state.Output))
                {
                    PotteryQualityHooks.TransferReplacedStack(__0, __state.Input, __3);
                }

                PotteryQualityHooks.TransferReplacedStack(__0, __state.Input, __2);
            }
        }

        [HarmonyPatch]
        internal static class MealItemChangePatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BlockCookedContainerBase), "SetServingsMaybeEmpty");
                yield return AccessTools.DeclaredMethod(typeof(BlockCookedContainer), nameof(BlockCookedContainer.UpdateAndGetTransitionStates));
            }

            private static void Prefix(ItemSlot __1, out ItemStack? __state) => __state = __1.Itemstack;

            private static void Postfix(IWorldAccessor __0, ItemSlot __1, ItemStack? __state) => PotteryQualityHooks.TransferReplacedStack(__0, __state, __1);
        }

        [HarmonyPatch(typeof(BlockCookedContainerBase), "ServeIntoStack")]
        internal static class FilledCrockPatch
        {
            internal static List<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => CarryAtReplacement(
                instructions, OpCodes.Ldarg_1, OpCodes.Ldarg_3, AccessTools.Method(typeof(PotteryHeatHooks), nameof(CarryQuality)),
                "crock filled from an item");
        }

        private static ItemStack CarryQuality(ItemStack product, ItemSlot oldSlot, IWorldAccessor? world)
        {
            PotteryQualityHooks.CopyItemQuality(world, oldSlot.Itemstack, product);
            return product;
        }

        private static List<CodeInstruction> CarryAtReplacement(IEnumerable<CodeInstruction> instructions, OpCode slot, OpCode context, MethodInfo transfer, string operation)
        {
            List<CodeInstruction> body = [.. instructions];
            ConstructorInfo constructor = AccessTools.Constructor(typeof(ItemStack), [typeof(Block), typeof(int)]);
            List<CodeInstruction> matches = body.FindAll(instruction => instruction.opcode == OpCodes.Newobj && Equals(instruction.operand, constructor));
            RequireMatches(matches.Count, 1, operation);
            body.InsertRange(body.IndexOf(matches[0]) + 1, [new(slot), new(context), new(OpCodes.Call, transfer)]);
            return body;
        }

        [HarmonyPatch]
        internal static class PlacedMealServingPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BlockEntityCookedContainer), nameof(BlockEntityCookedContainer.ServeInto));
                yield return AccessTools.DeclaredMethod(typeof(BlockEntityCrock), nameof(BlockEntityCrock.ServeInto));
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => CarryAtReplacement(instructions, OpCodes.Ldarg_2, OpCodes.Ldarg_0, AccessTools.Method(typeof(PlacedMealServingPatch), nameof(CarryCrockQuality)), "crock filled from a placed meal container");

            private static ItemStack CarryCrockQuality(ItemStack filled, ItemSlot target, BlockEntityContainer meal)
                => CarryQuality(filled, target, meal.Api?.World);
        }

        [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractStep))]
        internal static class EmptyCruciblePatch
        {
            internal static List<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => CarryAtReplacement(instructions, OpCodes.Ldarg_2, OpCodes.Ldarg_3, AccessTools.Method(typeof(EmptyCruciblePatch), nameof(CarryCrucibleQuality)), "crucible emptied after pouring");

            private static ItemStack CarryCrucibleQuality(ItemStack empty, ItemSlot slot, EntityAgent player) => CarryQuality(empty, slot, player.World);
        }

        [HarmonyPatch(typeof(BlockCookedContainer), "OnSmeltAttempt")]
        internal static class DirtyPotPatch
        {
            private const int INPUT_SLOT = 1;

            private static ItemSlot? InputSlot(InventoryBase inventory) => inventory is InventorySmelting && inventory.Count > INPUT_SLOT
                ? inventory[INPUT_SLOT]
                : null;

            private static void Prefix(InventoryBase __0, out ItemStack? __state) => __state = InputSlot(__0)?.Itemstack;

            private static void Postfix(InventoryBase __0, ICoreAPI ___api, ItemStack? __state) => PotteryQualityHooks.TransferReplacedStack(___api?.World, __state, InputSlot(__0));
        }
    }
}
