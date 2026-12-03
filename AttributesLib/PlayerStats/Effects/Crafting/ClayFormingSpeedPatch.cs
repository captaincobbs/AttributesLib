using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using HarmonyLib;

using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch("Vintagestory.Client.NoObf.SystemMouseInWorldInteractions", "HandleMouseInteractionsBlockSelected")]
    internal static class ClayFormingSpeedPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            List<CodeInstruction> body = [.. instructions];
            MethodInfo repeatDelay = AccessTools.DeclaredMethod(original.DeclaringType, "BuildRepeatDelay", [typeof(ClientMain)]);
            int[] matches = [.. Enumerable.Range(0, body.Count).Where(index => body[index].Calls(repeatDelay))];
            RequireMatches(matches.Length, 1, "clayforming repeat delay");
            FieldInfo game = AccessTools.Field(original.DeclaringType, "game");
            body.InsertRange(matches[0] + 1,
            [
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, game),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ClayFormingSpeedPatch), nameof(ScaleDelay)))
            ]);
            return body;
        }

        private static float ScaleDelay(float delay, ClientMain game)
        {
            return game.EntityPlayer is not { Stats: { } stats } player || game.BlockSelection is not { } selection ||
                player.ActiveHandItemSlot?.Itemstack?.Collectible is not ItemClay ||
                (selection.Block ?? game.BlockAccessor.GetBlock(selection.Position)) is not BlockClayForm
                ? delay
                : ScaleDelayForSpeed(delay, PlayerStatHooks.ReadStat(stats, PlayerStatCodes.CLAY_FORMING_SPEED_MUL));
        }

        internal static float ScaleDelayForSpeed(float delay, float speed) => delay / Math.Clamp(speed, 0.1f, 10f);
    }
}
