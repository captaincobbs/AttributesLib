using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using HarmonyLib;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(EntityBehaviorTemporalStabilityAffected), nameof(EntityBehaviorTemporalStabilityAffected.OnGameTick))]
    internal static class TemporalStabilityConsequencePatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> body = [.. instructions];
            MethodInfo receiveDamage = AccessTools.Method(typeof(Entity), nameof(Entity.ReceiveDamage), [typeof(DamageSource), typeof(float)]);
            FieldInfo worldWarp = AccessTools.Field(typeof(DefaultShaderUniforms), nameof(DefaultShaderUniforms.GlobalWorldWarp));
            FieldInfo glitch = AccessTools.Field(typeof(DefaultShaderUniforms), nameof(DefaultShaderUniforms.GlitchStrength));
            MethodInfo scaleWarp = AccessTools.Method(typeof(TemporalStabilityConsequencePatch), nameof(ScaleWarp));
            MethodInfo applyDamage = AccessTools.Method(typeof(TemporalStabilityConsequencePatch), nameof(ApplyDamage));

            RequireMatches(body.Count(instruction => instruction.Calls(receiveDamage)), 1, "low temporal stability damage");
            RequireMatches(body.Count(instruction => instruction.StoresField(worldWarp)), 1, "temporal world warp");

            foreach (CodeInstruction instruction in body)
            {
                if (instruction.Calls(receiveDamage))
                {
                    yield return new CodeInstruction(instruction) { opcode = OpCodes.Call, operand = applyDamage };
                }
                else if (instruction.StoresField(worldWarp) || instruction.StoresField(glitch))
                {
                    yield return new CodeInstruction(instruction) { opcode = OpCodes.Ldarg_0, operand = null };
                    yield return new CodeInstruction(OpCodes.Call, scaleWarp);
                    yield return new CodeInstruction(OpCodes.Stfld, instruction.operand);
                }
                else
                {
                    yield return instruction;
                }
            }
        }

        private static float ScaleWarp(float strength, EntityBehaviorTemporalStabilityAffected behavior)
            => Reduce(strength, behavior.entity, PlayerStatCodes.STABILITY_WARPING_RESISTANCE);

        private static bool ApplyDamage(Entity target, DamageSource source, float damage)
        {
            float adjustedDamage = Reduce(damage, target, PlayerStatCodes.STABILITY_DAMAGE_RESISTANCE);
            return adjustedDamage > 0f && target.ReceiveDamage(source, adjustedDamage);
        }

        private static float Reduce(float amount, Entity target, string code)
        {
            if (target is EntityPlayer { Stats: { } stats })
            {
                return amount * (1f - Math.Clamp(PlayerStatHooks.ReadStat(stats, code) - 1f, 0f, 1f));
            }

            return amount;
        }
    }
}
