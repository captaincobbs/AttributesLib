using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    [HarmonyPatch]
    internal static class AnimalBehaviorPatch
    {
        private static TagSetFast _animals;
        private static TagSetFast _predators;
        private static TagSetFast _rusted;
        private static readonly ConditionalWeakTable<Entity, Dictionary<string, long>> _provocations = [];

        internal static void InitializeTags(ICoreAPI api)
        {
            _animals = api.EntityTagRegistry.CreateTagSet("animal");
            _predators = api.EntityTagRegistry.CreateTagSet("predator");
            _rusted = api.EntityTagRegistry.CreateTagSet("rust-creature");
        }

        internal static void RecordHit(Entity animal, EntityPlayer player)
        {
            if ((animal.Tags.Overlaps(_animals) || animal.Tags.Overlaps(_rusted)) && player.PlayerUID is { } playerUid)
            {
                Dictionary<string, long> players = _provocations.GetOrCreateValue(animal);
                long now = animal.World.ElapsedMilliseconds;
                foreach (string uid in new List<string>(players.Keys))
                {
                    if (players[uid] <= now)
                    {
                        players.Remove(uid);
                    }
                }
                players[playerUid] = now + 120_000;
            }
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetable), "IsTargetableEntity");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetableR), "IsTargetableEntity");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetable), "IsTargetableEntityNoTagsNoAll");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetable), "IsTargetableEntityNoTagsAll");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetable), "CanSense");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetableR), "CanSense");
        }

        private static void Postfix(object __instance, EntityAgent ___entity, Entity? __0, ref bool __result)
        {
            if (!__result || __0 is not EntityPlayer { Stats: { } stats } player || ___entity.World?.Side != EnumAppSide.Server)
            {
                return;
            }

            if (___entity.Tags.Overlaps(_rusted) &&
                __instance is AiTaskSeekEntity or AiTaskSeekEntityR or AiTaskMeleeAttack or AiTaskMeleeAttackR or
                    AiTaskThrowAtEntity or AiTaskShootAtEntityR or AiTaskTurretMode or AiTaskStayInRange or AiTaskStayInRangeR)
            {
                if (PlayerStatHooks.ReadStat(stats, PlayerStatCodes.RUSTED_PASSIVE) > 1f && !WasProvoked(___entity, player))
                {
                    __result = false;
                }

                return;
            }

            if (!___entity.Tags.Overlaps(_animals))
            {
                return;
            }

            bool flee = __instance is AiTaskFleeEntity or AiTaskFleeEntityR;
            bool attack = __instance is AiTaskSeekEntity or AiTaskSeekEntityR or AiTaskMeleeAttack or AiTaskMeleeAttackR;
            bool predator = ___entity.Tags.Overlaps(_predators);
            bool domesticated = ___entity.WatchedAttributes.GetInt("generation") > 0;
            string? stat = domesticated ? (flee && !predator ? PlayerStatCodes.DOMESTICATED_ANIMAL_NO_FLEE : null) : predator && attack ? PlayerStatCodes.WILD_ANIMAL_PASSIVE : !predator && flee ? PlayerStatCodes.WILD_ANIMAL_NO_FLEE : null;
            if (stat is null || stats.GetBlended(stat) <= 1f || WasProvoked(___entity, player))
            {
                return;
            }

            __result = false;
        }

        private static bool WasProvoked(Entity creature, EntityPlayer player)
        {
            return player.PlayerUID is { } uid && _provocations.TryGetValue(creature, out Dictionary<string, long>? recent) &&
                recent.TryGetValue(uid, out long expiry) && expiry > creature.World.ElapsedMilliseconds;
        }
    }
}
