using System.Linq;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch(typeof(EntityBehaviorHealth), nameof(EntityBehaviorHealth.OnEntityReceiveDamage))]
    internal static class TargetDamagePatch
    {
        private static TagSetFast animalTag;
        private static TagSetFast rustedTag;

        internal static void InitializeTags(ICoreAPI api)
        {
            animalTag = api.EntityTagRegistry.CreateTagSet("animal");
            rustedTag = api.EntityTagRegistry.CreateTagSet("rust-creature");
        }

        private static void Prefix(EntityBehaviorHealth __instance, DamageSource? damageSource, ref float damage)
        {
            Entity target = __instance.entity;
            if (target.World.Side != EnumAppSide.Server || damage <= 0f || damageSource is null || damageSource.Type == EnumDamageType.Heal || damageSource.GetCauseEntity() is not EntityPlayer attacker || attacker == target)
            {
                return;
            }

            damage *= Multiplier(attacker, PlayerStatCodes.GlobalDamage);
            // Do not read the held item for a projectile, it could have changed since firing
            if (damageSource.SourceEntity is EntityProjectileBase ||
                (damageSource.SourceEntity == attacker &&
                 attacker.Player?.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible.CollectibleBehaviors.OfType<ToolTraitBehavior>().Any(behavior => behavior.IsWeapon) == true))
            {
                damage *= Multiplier(attacker, PlayerStatCodes.WeaponDamage);
            }

            if (damageSource.SourceEntity == attacker && attacker.Player?.InventoryManager.ActiveHotbarSlot.Empty == true)
            {
                damage *= Multiplier(attacker, PlayerStatCodes.BareHandDamage);
            }

            if (target is EntityPlayer)
            {
                damage *= Multiplier(attacker, PlayerStatCodes.PlayersDamage);
            }
            else if (target.Tags.Overlaps(rustedTag))
            {
                damage *= Multiplier(attacker, PlayerStatCodes.RustedDamage);
            }
            else if (target.Tags.Overlaps(animalTag))
            {
                damage *= Multiplier(attacker, PlayerStatCodes.AnimalsDamage);
            }
        }
    }
}
