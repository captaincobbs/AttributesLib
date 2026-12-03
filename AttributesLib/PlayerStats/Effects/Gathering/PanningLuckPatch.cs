using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(BlockPan), nameof(BlockPan.OnHeldInteractStop))]
    internal static class PanningLuckPatch
    {
        private static readonly MethodInfo _createDropMethod = AccessTools.DeclaredMethod(typeof(BlockPan), "CreateDrop", [typeof(EntityAgent), typeof(string)]);
        private static readonly Action<BlockPan, EntityAgent, string> _createDrop = AccessTools.MethodDelegate<Action<BlockPan, EntityAgent, string>>(_createDropMethod);
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> body = [.. instructions];
            RequireMatches(body.Count(instructions => instructions.Calls(_createDropMethod)), 1, "panning luck");

            int dropCallIndex = body.FindIndex(instruction => instruction.Calls(_createDropMethod));
            body[dropCallIndex] = new CodeInstruction(body[dropCallIndex])
            {
                opcode = OpCodes.Call,
                operand = AccessTools.Method(typeof(PanningLuckPatch), nameof(CreateDropsWithLuck))
            };

            return body;
        }

        private static void CreateDropsWithLuck(BlockPan pan, EntityAgent byEntity, string fromBlockCode)
        {
            _createDrop(pan, byEntity, fromBlockCode);
            if (byEntity is EntityPlayer player)
            {
                float luck = player.Stats.GetBlended(PlayerStatCodes.PANNING_LUCK) - 1f;
                if (luck > 0f)
                {
                    int extraRolls = GameMath.RoundRandom(player.World.Rand, luck);
                    for (int roll = 0; roll < extraRolls; roll++)
                    {
                        _createDrop(pan, player, fromBlockCode);
                    }
                }
            }
        }
    }
}
