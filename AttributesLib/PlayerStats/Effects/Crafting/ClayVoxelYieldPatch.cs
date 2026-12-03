using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch]
    internal static class ClayVoxelYieldPatch
    {
        internal const int VANILLA_VOXELS = 25;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(ItemClay), nameof(ItemClay.OnHeldInteractStart));
            yield return AccessTools.DeclaredMethod(typeof(ItemClay), nameof(ItemClay.OnHeldInteractStop));
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            if (original.Name == nameof(ItemClay.OnHeldInteractStart))
            {
                MethodInfo putClay = AccessTools.Method(typeof(BlockEntityClayForm), nameof(BlockEntityClayForm.PutClay));
                MethodInfo replacement = AccessTools.Method(typeof(ClayVoxelYieldPatch), nameof(PutInitialClay));
                return ReplaceCall(instructions, putClay, replacement, OpCodes.Ldarg_2, "initial clay voxels");
            }

            List<CodeInstruction> body = [.. instructions];
            FieldInfo availableVoxels = AccessTools.Field(typeof(BlockEntityClayForm), nameof(BlockEntityClayForm.AvailableVoxels));
            MethodInfo adjust = AccessTools.Method(typeof(ClayVoxelYieldPatch), nameof(AdjustVoxelAmount));
            int[] matches = [.. Enumerable.Range(1, body.Count - 3).Where(index => body[index - 1].LoadsField(availableVoxels) && body[index].LoadsConstant(VANILLA_VOXELS) && body[index + 1].opcode == OpCodes.Add && body[index + 2].StoresField(availableVoxels))];
            RequireMatches(matches.Length, 1, "refill clay voxels");
            body.InsertRange(matches[0] + 1,
            [
                new CodeInstruction(OpCodes.Ldarg_3),
                new CodeInstruction(OpCodes.Call, adjust)
            ]);
            int[] refillChecks = [.. Enumerable.Range(0, body.Count - 2).Where(index =>
                body[index].LoadsField(availableVoxels) && body[index + 1].LoadsConstant(0) &&
                (body[index + 2].opcode == OpCodes.Bgt || body[index + 2].opcode == OpCodes.Bgt_S))];
            RequireMatches(refillChecks.Length, 1, "clay refill check");
            body.InsertRange(refillChecks[0] + 1,
            [
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Ldarg_3),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ClayVoxelYieldPatch), nameof(GetVanillaRefillBalance)))
            ]);
            return body;
        }

        private static void PutInitialClay(BlockEntityClayForm form, ItemSlot slot, EntityAgent player)
        {
            form.PutClay(slot);
            int extraVoxels = AdjustVoxelAmount(VANILLA_VOXELS, player) - VANILLA_VOXELS;
            if (extraVoxels != 0)
            {
                form.AvailableVoxels += extraVoxels;
                form.MarkDirty();
            }
        }

        private static int GetVanillaRefillBalance(int available, ItemSlot slot, EntityAgent agent)
        {
            // Larger brushes debit clay when applying the stroke on each side, including when the server handles the stroke packet.
            return ClayBrushPatch.GetSelectedWidth(slot, agent as EntityPlayer) > 0 ? 1 : available;
        }

        internal static int AdjustVoxelAmount(int amount, EntityAgent agent)
        {
            if (agent is not EntityPlayer { Stats: { } stats })
            {
                return amount;
            }

            float extraVoxels = PlayerStatHooks.ReadStat(stats, PlayerStatCodes.CLAYFORMING_POINTS) - 1f;
            return Math.Max(0, amount + (int)MathF.Round(extraVoxels));
        }
    }
}
