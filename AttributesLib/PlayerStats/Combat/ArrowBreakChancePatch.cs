using System;
using System.Diagnostics.CodeAnalysis;

using AttributesLib.Lifecycle;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Combat
{
    [HarmonyPatch(typeof(EntityProjectileBase), nameof(EntityProjectileBase.SpawnProjectile))]
    internal static class ArrowBreakChancePatch
    {
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Prefix(Entity __0, EntityAgent __1)
        {
            if (__0 is EntityProjectileBase projectile && __1 is EntityPlayer player && player.Stats is not null && player.World?.Side == EnumAppSide.Server && GameHooks.TryGet(player.World, out _) && projectile.ProjectileStack?.Collectible is ItemArrow)
            {
                float multiplier = PlayerStatHooks.ReadStat(player.Stats, PlayerStatCodes.ARROW_BREAK_CHANCE);
                if (multiplier == 1f)
                {
                    return;
                }

                projectile.DropOnImpactChance = 1f - Math.Clamp((1f - projectile.DropOnImpactChance) * multiplier, 0f, 1f);
            }
        }
    }
}
