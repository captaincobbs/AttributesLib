using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace AttributesLib.PlayerStats
{
    internal static class BlockReachHandler
    {
        private const string CAPACITY_KEY = "attributeslib:blockReach";

        internal static void Refresh(IServerPlayer player)
        {
            if (player.WorldData.CurrentGameMode != EnumGameMode.Survival || player.Entity is not { Stats: { } stats } entity)
            {
                return;
            }

            ItemStack? heldItem = player.InventoryManager.ActiveHotbarSlot?.Itemstack;
            ToolTraitBehavior? toolTraits = heldItem?.Collectible.GetCollectibleBehavior<ToolTraitBehavior>(false);
            float bonus = PlayerStatHooks.ReadStat(stats, PlayerStatCodes.GLOBAL_REACH) - 1f + (toolTraits?.GetReachBonus(entity) ?? 0f);
            float current = player.WorldData.PickingRange;
            float range = PlayerEffectPersistence.ResolveCapacity(
                entity.Attributes, CAPACITY_KEY, current, GlobalConstants.DefaultPickingRange, bonus, 1f);
            if (current != range)
            {
                player.WorldData.PickingRange = range;
                player.BroadcastPlayerData();
            }
        }
    }
}
