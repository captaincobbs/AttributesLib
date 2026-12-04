using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(EntityBehaviorHarvestable), nameof(EntityBehaviorHarvestable.GenerateDrops))]
    internal static class AnimalHarvestYieldPatch
    {
        private static TagSetFast _animalTag;
        private static TagSetFast _rustedTag;

        internal static void InitializeTags(ICoreAPI api)
        {
            _animalTag = api.EntityTagRegistry.CreateTagSet("animal");
            _rustedTag = api.EntityTagRegistry.CreateTagSet("rust-creature");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo roll = AccessTools.Method(typeof(BlockDropItemStack), nameof(BlockDropItemStack.GetNextItemStack), [typeof(float)]);
            MethodInfo nativePenalty = AccessTools.PropertyGetter(typeof(EntityBehaviorHarvestable), "dropQuantityMultiplier");
            MethodInfo adjustPenalty = AccessTools.Method(typeof(AnimalHarvestYieldPatch), nameof(AdjustCarcassPenalty));
            MethodInfo adjustedRoll = AccessTools.Method(typeof(AnimalHarvestYieldPatch), nameof(RollAnimalDrop));
            int matches = 0;
            int penaltyMatches = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(roll))
                {
                    matches++;
                    yield return new CodeInstruction(instruction) { opcode = OpCodes.Ldarg_0, operand = null };
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Call, adjustedRoll);
                }
                else
                {
                    yield return instruction;
                    if (instruction.Calls(nativePenalty))
                    {
                        penaltyMatches++;
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Ldarg_1);
                        yield return new CodeInstruction(OpCodes.Call, adjustPenalty);
                    }
                }
            }

            RequireMatches(matches, 1, "animal harvest yield");
            RequireMatches(penaltyMatches, 1, "ruined carcass yield");
        }

        private static float AdjustCarcassPenalty(float nativeFactor, EntityBehaviorHarvestable harvest, IPlayer? player)
            => harvest.entity.Tags.Overlaps(_animalTag) ? RuinedCarcass.Adjust(nativeFactor, player) : nativeFactor;

        private static ItemStack? RollAnimalDrop(BlockDropItemStack drop, float multiplier, EntityBehaviorHarvestable harvest, IPlayer? harvester)
        {
            if (harvester?.Entity is not { } player)
            {
                return drop.GetNextItemStack(multiplier);
            }

            if (harvest.entity.Tags.Overlaps(_rustedTag))
            {
                return drop.GetNextItemStack(multiplier * Multiplier(player, PlayerStatCodes.RUSTED_SALVAGE_YIELD_MUL));
            }

            if (harvest.entity.Tags.Overlaps(_animalTag))
            {
                multiplier *= Multiplier(player, PlayerStatCodes.ANIMAL_ALL_YIELD_MUL);
                if (drop.ResolvedItemstack?.Collectible.Code is { Domain: "game" } itemCode)
                {
                    string? stat = itemCode.Path switch
                    {
                        "redmeat-raw" or "bushmeat-raw" or "poultry-raw" => PlayerStatCodes.ANIMAL_MEAT_YIELD_MUL,
                        "bone" or "bone-fish" or "bone-tiny" => PlayerStatCodes.ANIMAL_BONE_YIELD_MUL,
                        "fat" => PlayerStatCodes.ANIMAL_FAT_YIELD_MUL,
                        _ when itemCode.Path.StartsWith("hide-raw-", StringComparison.Ordinal) => PlayerStatCodes.ANIMAL_HIDE_YIELD_MUL,
                        _ => null
                    };

                    if (stat is not null)
                    {
                        multiplier *= Multiplier(player, stat);
                    }
                }
            }

            return drop.GetNextItemStack(multiplier);
        }
    }
}
