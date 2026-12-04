using System;
using System.Collections.Generic;
using System.Reflection;

using AttributesLib.Definitions;
using AttributesLib.Lifecycle;
using AttributesLib.Transfers;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.Common;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    internal static class FireclayBrickQuality
    {
        internal const string QUALITY_CODE = "attributeslib:fireclay-brick-recovery";

        private static bool IsFiredBrick(ItemStack stack)
            => stack.Collectible.Code is { Domain: "game", Path: "burnedbrick-fire" };

        private static int BrickCount(AssetLocation? code) => code switch
        {
            { Domain: "game", Path: "bloomerychimney" } => 4,
            { Domain: "game" } when code.Path.StartsWith("bloomerybase-", StringComparison.Ordinal) => 8,
            _ => 0
        };

        [HarmonyPatch(typeof(InventoryCraftingGrid), "FoundMatch")]
        internal static class CraftingPatch
        {
            internal static void Postfix(GridRecipe __0, ICoreAPI ___Api, string ___playerUID, ItemSlot[] ___slots, ItemSlot ___outputSlot)
            {
                if (___outputSlot.Itemstack is not { Collectible.Code: { } code } product)
                {
                    return;
                }

                bool rawBrick = code is { Domain: "game", Path: "rawbrick-fire" };
                if ((!rawBrick && BrickCount(code) == 0) || !GameHooks.TryGet(___Api, out AttributesAPI? attributes) ||
                    attributes is null || !attributes.Registry.TryGet(QUALITY_CODE, out AttributeDefinition<float>? quality) ||
                    quality is null)
                {
                    return;
                }

                if (rawBrick)
                {
                    EntityPlayer? player = string.IsNullOrEmpty(___playerUID) ? null : ___Api.World.PlayerByUid(___playerUID)?.Entity;
                    float reduction = Math.Clamp(1f - PlayerStatPatchUtilities.Multiplier(player, PlayerStatCodes.FIRECLAY_BRICK_BLOOMERY_BREAK_REDUCTION), 0f, 1f);
                    if (reduction > 0f)
                    {
                        attributes.GetStore(product).Set(quality, reduction);
                    }
                }
                else if (TransferHooks.TryGetCraftingInputs(__0, ___slots, out List<(ItemStack Stack, int Quantity)> ingredients))
                {
                    List<AttributeTransferInput> bricks = [];
                    foreach ((ItemStack stack, int quantity) in ingredients)
                    {
                        if (IsFiredBrick(stack))
                        {
                            bricks.Add(new(attributes.GetStore(stack), quantity));
                        }
                    }

                    if (bricks.Count > 0)
                    {
                        attributes.Transfers.Transfer(new AttributeTransferMapping<float>(quality, quality, AttributeTransferPolicy.WeightedAverage),
                            new(bricks, attributes.GetStore(product), AttributeTransferKind.Crafting));
                    }
                }
            }
        }

        [HarmonyPatch]
        internal static class RecoveryPatch
        {
            internal static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(Block), nameof(Block.GetDrops));
                yield return AccessTools.DeclaredMethod(typeof(BlockBloomery), nameof(BlockBloomery.GetDrops));
            }

            internal static void Postfix(Block __instance, IWorldAccessor __0, BlockPos __1, ItemStack[]? __result)
            {
                int totalBricks = BrickCount(__instance.Code);
                if (totalBricks == 0 || __1 is null || __result is not { Length: > 0 } || __0.Side != EnumAppSide.Server ||
                    !GameHooks.TryGet(__0, out AttributesAPI? attributes) || attributes is null ||
                    !attributes.Registry.TryGet(QUALITY_CODE, out AttributeDefinition<float>? quality) || quality is null ||
                    __0.BlockAccessor.GetChunkAtBlockPos(__1) is null ||
                    __0.BlockAccessor.GetBlock(__1).BlockId != __instance.BlockId)
                {
                    return;
                }

                float reduction = attributes.GetStore(__1).Get(quality);
                if (reduction <= 0f)
                {
                    return;
                }

                ItemStack? firstBrick = null;
                int recovered = 0;
                foreach (ItemStack stack in __result)
                {
                    if (stack is not null && IsFiredBrick(stack))
                    {
                        firstBrick ??= stack;
                        recovered += stack.StackSize;
                        attributes.GetStore(stack).Set(quality, reduction);
                    }
                }

                if (firstBrick is not null && recovered < totalBricks)
                {
                    firstBrick.StackSize += GameMath.RoundRandom(__0.Rand, (totalBricks - recovered) * reduction);
                }
            }
        }
    }
}
