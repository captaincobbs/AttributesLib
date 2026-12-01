using System;
using System.Runtime.CompilerServices;
using System.Threading;

using AttributesLib.PlayerStats;
using AttributesLib.PlayerStats.Combat;
using AttributesLib.PlayerStats.Movement;
using AttributesLib.PlayerStats.Survival;

using HarmonyLib;

using Vintagestory.API.Common;

namespace AttributesLib.Lifecycle
{
    internal static class GameHooks
    {
        private const string HarmonyId = "attributeslib.lifecycle";
        private static readonly Lock gate = new();
        private static readonly ConditionalWeakTable<ICoreAPI, AttributesAPI> apis = [];
        private static readonly ConditionalWeakTable<IWorldAccessor, AttributesAPI> worlds = [];
        private static Harmony? harmony;
        private static int users;

        internal static void Register(ICoreAPI api, AttributesAPI attributes)
        {
            lock (gate)
            {
                if (apis.TryGetValue(api, out _))
                {
                    return;
                }

                apis.Add(api, attributes);
                if (api.World is not null)
                {
                    worlds.AddOrUpdate(api.World, attributes);
                }

                users++;
                if (harmony is null)
                {
                    harmony = new Harmony(HarmonyId);
                    try
                    {
                        harmony.CreateClassProcessor(typeof(StackingHooks.QueryScopePatch)).Patch();
                        harmony.CreateClassProcessor(typeof(StackingHooks.MergeQueryScopePatch)).Patch();
                        harmony.CreateClassProcessor(typeof(StackingHooks.QuantityPatch)).Patch();
                        harmony.CreateClassProcessor(typeof(StackingHooks.EqualityPatch)).Patch();
                        harmony.CreateClassProcessor(typeof(StackingHooks.MergePatch)).Patch();
                        harmony.CreateClassProcessor(typeof(TransferHooks.PlacementPatch)).Patch();
                        harmony.CreateClassProcessor(typeof(TransferHooks.RemovalPatch)).Patch();
                        harmony.CreateClassProcessor(typeof(TransferHooks.BreakScopePatch)).Patch();
                        harmony.CreateClassProcessor(typeof(TransferHooks.DropsPatch)).Patch();
                        harmony.CreateClassProcessor(typeof(TransferHooks.CraftingPatch)).Patch();
                        TryInstallProcessing(api, typeof(ProcessingHooks.SmeltCompatibilityPatch), typeof(ProcessingHooks.SmeltingPatch));

                        TryInstallProcessing(api, typeof(ProcessingHooks.QuernPatch));
                        TryInstallProcessing(api, typeof(ProcessingHooks.OvenPatch));
                        TryInstallProcessing(api, typeof(VanillaInteractionHooks.BlockPatch), typeof(VanillaInteractionHooks.HeldPatch));
                        TryInstallProcessing(api, typeof(VanillaInteractionHooks.EntityPatch), typeof(VanillaInteractionHooks.EntityAgentPatch));
                        TryInstallProcessing(api, typeof(VanillaInteractionHooks.InventoryPatch));
                        TryInstallProcessing(api, typeof(AdvancedProcessingHooks.BarrelPatch));
                        TryInstallProcessing(api, typeof(AdvancedProcessingHooks.CookingPotPatch));
                        TryInstallProcessing(api, typeof(LiquidMealHooks.LiquidPatch));
                        TryInstallProcessing(api, typeof(LiquidMealHooks.MealServingPatch));
                        TryInstallProcessing(api, typeof(WorkpieceHooks.AnvilMaterialPatch), typeof(WorkpieceHooks.AnvilFinishPatch));
                        TryInstallProcessing(api, typeof(WorkpieceHooks.ClayMaterialPatch), typeof(WorkpieceHooks.ClayFinishPatch));
                        TryInstallProcessing(api, typeof(WorkpieceHooks.KnappingFinishPatch));
                        TryInstallProcessing(api, typeof(FiringHooks.PitKilnPatch));
                        TryInstallProcessing(api, typeof(FiringHooks.BeehiveKilnPatch));
                        TryInstallProcessing(api, typeof(FiringHooks.BloomeryPatch));
                        TryInstallProcessing(api, typeof(DamageResistancePatch));
                        TryInstallProcessing(api, typeof(ArrowBreakChancePatch));
                        TryInstallProcessing(api, typeof(BowDrawSpeedPatch));
                        TryInstallProcessing(api, typeof(HealingItemSpeedPatch));
                        TryInstallProcessing(api, typeof(HealingItemEffectivenessPatch));
                        TryInstallProcessing(api, typeof(NutritionDecayPatch));
                        TryInstallProcessing(api, typeof(TemperatureTolerancePatch));
                        TryInstallProcessing(api, typeof(SwimPatch));
                        TryInstallProcessing(api, typeof(PlayerStatHooks.DurabilityPatch));
                        TryInstallProcessing(api, typeof(PlayerStatHooks.BreathInitializePatch), typeof(PlayerStatHooks.BreathTickPatch));
                    }
                    catch (Exception exception)
                    {
                        RemoveProcessing();
                        harmony.UnpatchAll(HarmonyId);
                        harmony = null;
                        api.Logger.Warning($"AttributesLib: Lifecycle hooks disabled: {exception.Message}");
                    }
                }
            }
        }

        private static void TryInstallProcessing(ICoreAPI api, params Type[] patches)
        {
            Harmony processingHarmony = new(HarmonyId + "." + patches[0].Name);
            try
            {
                foreach (Type patch in patches)
                {
                    processingHarmony.CreateClassProcessor(patch).Patch();
                }
            }
            catch (Exception exception)
            {
                processingHarmony.UnpatchAll(processingHarmony.Id);
                api.Logger.Warning($"AttributesLib: {patches[0].Name} disabled: {exception.Message}");
            }
        }

        private static void RemoveProcessing()
        {
            foreach (Type patch in new[] { typeof(ProcessingHooks.SmeltCompatibilityPatch), typeof(ProcessingHooks.QuernPatch), typeof(ProcessingHooks.OvenPatch), typeof(VanillaInteractionHooks.BlockPatch), typeof(VanillaInteractionHooks.EntityPatch), typeof(VanillaInteractionHooks.InventoryPatch), typeof(AdvancedProcessingHooks.BarrelPatch), typeof(AdvancedProcessingHooks.CookingPotPatch), typeof(LiquidMealHooks.LiquidPatch), typeof(LiquidMealHooks.MealServingPatch), typeof(WorkpieceHooks.AnvilMaterialPatch), typeof(WorkpieceHooks.ClayMaterialPatch), typeof(WorkpieceHooks.KnappingFinishPatch), typeof(FiringHooks.PitKilnPatch), typeof(FiringHooks.BeehiveKilnPatch), typeof(FiringHooks.BloomeryPatch), typeof(DamageResistancePatch), typeof(ArrowBreakChancePatch), typeof(BowDrawSpeedPatch), typeof(HealingItemSpeedPatch), typeof(HealingItemEffectivenessPatch), typeof(NutritionDecayPatch), typeof(TemperatureTolerancePatch), typeof(SwimPatch), typeof(PlayerStatHooks.DurabilityPatch), typeof(PlayerStatHooks.BreathInitializePatch) })
            {
                string id = HarmonyId + "." + patch.Name;
                new Harmony(id).UnpatchAll(id);
            }
        }

        internal static void Unregister(ICoreAPI api)
        {
            lock (gate)
            {
                if (!apis.Remove(api))
                {
                    return;
                }

                if (api.World is not null)
                {
                    worlds.Remove(api.World);
                }
                if (--users == 0)
                {
                    RemoveProcessing();
                    harmony?.UnpatchAll(HarmonyId);
                    harmony = null;
                }
            }
        }

        internal static bool TryGet(ICoreAPI? api, out AttributesAPI? attributes)
        {
            attributes = null;
            return api is not null && apis.TryGetValue(api, out attributes);
        }

        internal static bool TryGet(IWorldAccessor? world, out AttributesAPI? attributes)
        {
            attributes = null;
            return world is not null && worlds.TryGetValue(world, out attributes);
        }
    }
}
