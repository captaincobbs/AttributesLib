using System;

using Vintagestory.API.Common;

namespace AttributesLib.API
{
    /// <summary>Queries short lived vanilla character states that can be used as gameplay conditions.</summary>
    public static class CharacterConditions
    {
        private const double RESPAWN_GLOW_GAME_HOURS = 2d;

        /// <summary>True while the vanilla post-respawn glow is active.</summary>
        public static bool IsJustRevived(EntityPlayer player) => JustRevivedRemainingSeconds(player) > 0d;

        /// <summary>Seconds remaining in the vanilla post-respawn glow, or zero when it has ended.</summary>
        public static double JustRevivedRemainingSeconds(EntityPlayer player)
        {
            ArgumentNullException.ThrowIfNull(player);
            double hoursRemaining = RESPAWN_GLOW_GAME_HOURS - (player.World.Calendar.TotalHours - player.LastReviveTotalHours);
            double gameHoursPerSecond = player.World.Calendar.SpeedOfTime * player.World.Calendar.CalendarSpeedMul / 3600d;
            return hoursRemaining > 0d && gameHoursPerSecond > 0d ? hoursRemaining / gameHoursPerSecond : 0d;
        }
    }
}
