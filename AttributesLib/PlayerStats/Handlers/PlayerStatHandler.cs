using Vintagestory.API.Server;

namespace AttributesLib.PlayerStats
{
    internal static class PlayerStatHandler
    {
        public static void Refresh(IServerPlayer player)
        {
            BlockReachHandler.Refresh(player);
            BarCapacityHandler.Refresh(player);
        }
    }
}
