using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
        private static readonly ConditionalWeakTable<Entity, Dictionary<string, long>> _provocations = [];

        internal static void InitializeTags(ICoreAPI api)
        {
            _animals = api.EntityTagRegistry.CreateTagSet("animal");
            _predators = api.EntityTagRegistry.CreateTagSet("predator");
        }

        internal static void RecordHit(Entity animal, EntityPlayer player)
        {
            if (animal.Tags.Overlaps(_animals) && player.PlayerUID is { } playerUid)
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

        [SuppressMessage("CodeQuality", "IDE0051")]
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetable), "IsTargetableEntity");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetableR), "IsTargetableEntity");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetable), "IsTargetableEntityNoTagsNoAll");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetable), "IsTargetableEntityNoTagsAll");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetable), "CanSense");
            yield return AccessTools.DeclaredMethod(typeof(AiTaskBaseTargetableR), "CanSense");
        }

        [SuppressMessage("CodeQuality", "IDE0051")]
        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Postfix(object __instance, EntityAgent ___entity, Entity? __0, ref bool __result)
        {
            if (!__result || __0 is not EntityPlayer player || ___entity.World.Side != EnumAppSide.Server || !___entity.Tags.Overlaps(_animals))
            {
                return;
            }

            bool flee = __instance is AiTaskFleeEntity or AiTaskFleeEntityR;
            bool attack = __instance is AiTaskSeekEntity or AiTaskSeekEntityR or AiTaskMeleeAttack or AiTaskMeleeAttackR;
            bool predator = ___entity.Tags.Overlaps(_predators);
            bool domesticated = ___entity.WatchedAttributes.GetInt("generation") > 0;
            string? stat = domesticated ? (flee && !predator ? PlayerStatCodes.DOMESTICATED_ANIMAL_NO_FLEE : null) : predator && attack ? PlayerStatCodes.WILD_ANIMAL_PASSIVE : !predator && flee ? PlayerStatCodes.WILD_ANIMAL_NO_FLEE : null;
            if (stat is null || player.Stats.GetBlended(stat) <= 1f || (player.PlayerUID is { } uid && _provocations.TryGetValue(___entity, out Dictionary<string, long>? recent) && recent.TryGetValue(uid, out long expiry) && expiry > ___entity.World.ElapsedMilliseconds))
            {
                return;
            }

            __result = false;
        }
    }
}
