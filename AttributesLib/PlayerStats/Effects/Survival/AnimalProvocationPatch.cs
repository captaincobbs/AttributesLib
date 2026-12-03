using System.Diagnostics.CodeAnalysis;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(Entity), nameof(Entity.OnHurt))]
    internal static class AnimalProvocationPatch
    {
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Postfix(Entity __instance, DamageSource? __0, float __1)
        {
            if (__1 > 0f && __0 is not null && __0.Type != EnumDamageType.Heal && __instance.World.Side == EnumAppSide.Server && __0.GetCauseEntity() is EntityPlayer player)
            {
                AnimalBehaviorPatch.RecordHit(__instance, player);
            }
        }
    }
}
