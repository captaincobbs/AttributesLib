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
        private const string HARMONY_ID = "attributeslib.lifecycle";
        private static readonly Lock _gate = new();
        private static readonly ConditionalWeakTable<ICoreAPI, AttributesAPI> _apis = [];
        private static readonly ConditionalWeakTable<IWorldAccessor, AttributesAPI> _worlds = [];
        private static Harmony? _harmony;
        private static int _users;

        internal static void Register(ICoreAPI api, AttributesAPI attributes)
        {
            lock (_gate)
            {
                if (_apis.TryGetValue(api, out _))
                {
                    return;
                }

                _apis.Add(api, attributes);
                if (api.World is not null)
                {
                    _worlds.AddOrUpdate(api.World, attributes);
                }

                _users++;
                if (_harmony is null)
                {
                    _harmony = new Harmony(HARMONY_ID);
                    try
                    {
                        _harmony.CreateClassProcessor(typeof(StackingHooks.QueryScopePatch)).Patch();
                        _harmony.CreateClassProcessor(typeof(StackingHooks.MergeQueryScopePatch)).Patch();
                        _harmony.CreateClassProcessor(typeof(StackingHooks.QuantityPatch)).Patch();
                        _harmony.CreateClassProcessor(typeof(StackingHooks.EqualityPatch)).Patch();
                        _harmony.CreateClassProcessor(typeof(StackingHooks.MergePatch)).Patch();
                        _harmony.CreateClassProcessor(typeof(TransferHooks.PlacementPatch)).Patch();
                        _harmony.CreateClassProcessor(typeof(TransferHooks.RemovalPatch)).Patch();
                        _harmony.CreateClassProcessor(typeof(TransferHooks.BreakScopePatch)).Patch();
                        _harmony.CreateClassProcessor(typeof(TransferHooks.DropsPatch)).Patch();
                        _harmony.CreateClassProcessor(typeof(TransferHooks.CraftingPatch)).Patch();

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
                        TryInstallProcessing(api, typeof(StorageVesselHooks.PlacementPatch), typeof(StorageVesselHooks.LoadPatch), typeof(StorageVesselHooks.PickupPatch));
                        TryInstallProcessing(api, typeof(StorageVesselHooks.TooltipPatch));
                        TryInstallProcessing(api, typeof(PotteryQualityHooks.VesselInventoryPatch));
                        TryInstallProcessing(api, typeof(PotteryQualityHooks.VesselPerishTooltipPatch));
                        TryInstallProcessing(api, typeof(PotteryQualityHooks.ContainedCrockRatePatch), typeof(PotteryQualityHooks.PlacedCrockRatePatch), typeof(PotteryQualityHooks.CrockPlacementPatch), typeof(PotteryQualityHooks.CrockPickupPatch));
                        TryInstallProcessing(api, typeof(PotteryQualityHooks.CrockContainedInfoPatch));
                        TryInstallProcessing(api, typeof(PotteryHeatHooks.HeatingPatch));
                        TryInstallProcessing(api, typeof(PotteryHeatHooks.PlacedMealServingPatch));
                        TryInstallProcessing(api, typeof(PotteryHeatHooks.FilledCrockPatch));
                        TryInstallProcessing(api, typeof(PotteryHeatHooks.FirepitProductPatch));
                        TryInstallProcessing(api, typeof(PotteryHeatHooks.MealItemChangePatch));
                        TryInstallProcessing(api, typeof(PotteryHeatHooks.EmptyCruciblePatch));
                        TryInstallProcessing(api, typeof(PotteryHeatHooks.DirtyPotPatch));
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
                        _harmony.UnpatchAll(HARMONY_ID);
                        _harmony = null;
                        api.Logger.Warning($"AttributesLib: Lifecycle hooks disabled: {exception.Message}");
                    }
                }
            }
        }

        private static void TryInstallProcessing(ICoreAPI api, params Type[] patches)
        {
            Harmony processingHarmony = new(HARMONY_ID + "." + patches[0].Name);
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
            foreach (Type patch in new[] { typeof(ProcessingHooks.SmeltCompatibilityPatch), typeof(ProcessingHooks.QuernPatch), typeof(ProcessingHooks.OvenPatch), typeof(VanillaInteractionHooks.BlockPatch), typeof(VanillaInteractionHooks.EntityPatch), typeof(VanillaInteractionHooks.InventoryPatch), typeof(AdvancedProcessingHooks.BarrelPatch), typeof(AdvancedProcessingHooks.CookingPotPatch), typeof(LiquidMealHooks.LiquidPatch), typeof(LiquidMealHooks.MealServingPatch), typeof(WorkpieceHooks.AnvilMaterialPatch), typeof(WorkpieceHooks.ClayMaterialPatch), typeof(WorkpieceHooks.KnappingFinishPatch), typeof(FiringHooks.PitKilnPatch), typeof(FiringHooks.BeehiveKilnPatch), typeof(StorageVesselHooks.PlacementPatch), typeof(StorageVesselHooks.TooltipPatch), typeof(PotteryQualityHooks.VesselInventoryPatch), typeof(PotteryQualityHooks.VesselPerishTooltipPatch), typeof(PotteryQualityHooks.ContainedCrockRatePatch), typeof(PotteryQualityHooks.CrockContainedInfoPatch), typeof(PotteryHeatHooks.HeatingPatch), typeof(PotteryHeatHooks.PlacedMealServingPatch), typeof(PotteryHeatHooks.FirepitProductPatch), typeof(PotteryHeatHooks.FilledCrockPatch), typeof(PotteryHeatHooks.MealItemChangePatch), typeof(PotteryHeatHooks.EmptyCruciblePatch), typeof(PotteryHeatHooks.DirtyPotPatch), typeof(FiringHooks.BloomeryPatch), typeof(DamageResistancePatch), typeof(ArrowBreakChancePatch), typeof(BowDrawSpeedPatch), typeof(HealingItemSpeedPatch), typeof(HealingItemEffectivenessPatch), typeof(NutritionDecayPatch), typeof(TemperatureTolerancePatch), typeof(SwimPatch), typeof(PlayerStatHooks.DurabilityPatch), typeof(PlayerStatHooks.BreathInitializePatch) })
            {
                string id = HARMONY_ID + "." + patch.Name;
                new Harmony(id).UnpatchAll(id);
            }
        }

        internal static void Unregister(ICoreAPI api)
        {
            lock (_gate)
            {
                if (!_apis.Remove(api))
                {
                    return;
                }

                if (api.World is not null)
                {
                    _worlds.Remove(api.World);
                }
                if (--_users == 0)
                {
                    RemoveProcessing();
                    _harmony?.UnpatchAll(HARMONY_ID);
                    _harmony = null;
                }
            }
        }

        internal static bool TryGet(ICoreAPI? api, out AttributesAPI? attributes)
        {
            attributes = null;
            return api is not null && _apis.TryGetValue(api, out attributes);
        }

        internal static bool TryGet(IWorldAccessor? world, out AttributesAPI? attributes)
        {
            attributes = null;
            return world is not null && _worlds.TryGetValue(world, out attributes);
        }
    }
}
