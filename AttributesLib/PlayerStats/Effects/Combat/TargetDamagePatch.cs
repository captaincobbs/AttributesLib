using System.Diagnostics.CodeAnalysis;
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
        private static TagSetFast _animalTag;
        private static TagSetFast _rustedTag;

        internal static void InitializeTags(ICoreAPI api)
        {
            _animalTag = api.EntityTagRegistry.CreateTagSet("animal");
            _rustedTag = api.EntityTagRegistry.CreateTagSet("rust-creature");
        }

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Prefix(EntityBehaviorHealth __instance, DamageSource? damageSource, ref float damage)
        {
            Entity target = __instance.entity;
            if (target.World.Side != EnumAppSide.Server || damage <= 0f || damageSource is null || damageSource.Type == EnumDamageType.Heal || damageSource.GetCauseEntity() is not EntityPlayer attacker || attacker == target)
            {
                return;
            }

            damage *= Multiplier(attacker, PlayerStatCodes.GLOBAL_DAMAGE);
            // Do not read the held item for a projectile, it could have changed since firing
            if (damageSource.SourceEntity is EntityProjectileBase ||
                (damageSource.SourceEntity == attacker &&
                 attacker.Player?.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible.CollectibleBehaviors.OfType<ToolTraitBehavior>().Any(behavior => behavior.IsWeapon) == true))
            {
                damage *= Multiplier(attacker, PlayerStatCodes.WEAPON_DAMAGE);
            }

            if (damageSource.SourceEntity == attacker && attacker.Player?.InventoryManager.ActiveHotbarSlot.Empty == true)
            {
                damage *= Multiplier(attacker, PlayerStatCodes.BARE_HAND_DAMAGE);
            }

            if (target is EntityPlayer)
            {
                damage *= Multiplier(attacker, PlayerStatCodes.PLAYERS_DAMAGE);
            }
            else if (target.Tags.Overlaps(_rustedTag))
            {
                damage *= Multiplier(attacker, PlayerStatCodes.RUSTED_DAMAGE);
            }
            else if (target.Tags.Overlaps(_animalTag))
            {
                damage *= Multiplier(attacker, PlayerStatCodes.ANIMALS_DAMAGE);
            }
        }
    }
}
