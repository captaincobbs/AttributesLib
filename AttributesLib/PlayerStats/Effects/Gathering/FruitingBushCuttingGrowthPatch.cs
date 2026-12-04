using System;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(Block), nameof(Block.DoPlaceBlock))]
    internal static class FruitingBushCuttingGrowthPatch
    {
        private static readonly AccessTools.FieldRef<BEBehaviorFruitingBushCutting, double> _maturityDay =
            AccessTools.FieldRefAccess<BEBehaviorFruitingBushCutting, double>("matureTotalDays");

        internal static void Postfix(Block __instance, IWorldAccessor __0, IPlayer? __1, BlockSelection __2, bool __result)
        {
            if (!__result || __0.Side != EnumAppSide.Server || __1 is null ||
                !__instance.HasBehavior<BlockBehaviorFruitingBushCutting>())
            {
                return;
            }

            float multiplier = PlayerStatPatchUtilities.Multiplier(__1.Entity, PlayerStatCodes.CUTTING_GROWTH_RATE);
            if (multiplier == 1f || __0.BlockAccessor.GetBlockEntity(__2.Position) is not { } blockEntity ||
                blockEntity.GetBehavior<BEBehaviorFruitingBushCutting>() is not { } cutting)
            {
                return;
            }

            ref double maturity = ref _maturityDay(cutting);
            double today = __0.Calendar.TotalDays;
            if (maturity > today)
            {
                maturity = today + (maturity - today) / Math.Max(0.05f, multiplier);
                blockEntity.MarkDirty();
            }
        }
    }
}
