using System;
using System.Threading;

using AttributesLib.PlayerStats.Effects;

using HarmonyLib;

using Vintagestory.API.Common;

namespace AttributesLib.PlayerStats
{
    public sealed class PlayerEffectPatchSystem : ModSystem
    {
        private const string HARMONY_OWNER = "attributeslib.player-effects";
        private static readonly Lock _patchLock = new();
        private static int _users;
        private bool _registered;

        private static readonly ITraitPatch[] _traitPatches =
        [
            new AttributedPatch(typeof(CrouchPatch)),
            new AttributedPatch(typeof(DryingPatch)),
            new AttributedPatch(typeof(WateringPatch)),
            new AttributedPatch(typeof(BerryYieldPatch)),
            new AttributedPatch(typeof(FruitYieldPatch)),
            new AttributedPatch(typeof(FruitingBushHarvestSpeedPatch)),
            new AttributedPatch(typeof(FertilizerPatch)),
            new AttributedPatch(typeof(WormYieldPatch)),
            new AttributedPatch(typeof(ManualHarvestSpeedPatch)),
            new AttributedPatch(typeof(ResinYieldPatch)),
            new AttributedPatch(typeof(ShieldProtectionPatch)),
            new AttributedPatch(typeof(WearableRepairPatch)),
            new AttributedPatch(typeof(BoatPatch)),
            new AttributedPatch(typeof(MountPatch)),
            new AttributedPatch(typeof(TemporalStabilityPatch)),
            new AttributedPatch(typeof(TemporalStabilityConsequencePatch)),
            new AttributedPatch(typeof(TemporalGearStabilityPatch)),
            new AttributedPatch(typeof(ArmorPenaltyPatch)),
            new AttributedPatch(typeof(ArmorProtectionPatch)),
            new AttributedPatch(typeof(RegenPatch)),
            new AttributedPatch(typeof(HealthStatusTrackingPatch)),
            new AttributedPatch(typeof(HealingItemStatusTrackingPatch)),
            new AttributedPatch(typeof(FruitingBushCuttingPatch)),
            new AttributedPatch(typeof(FruitingBushCuttingGrowthPatch)),
            new RegisteredPatch(nameof(GatheringTraitPatch), GatheringTraitPatch.Register),
            new RegisteredPatch(nameof(EggYieldPatch), EggYieldPatch.Register),
            new RegisteredPatch(nameof(MerchantPricePatch), MerchantPricePatch.Register),
            new AttributedPatch(typeof(PanningLuckPatch)),
            new AttributedPatch(typeof(PanningSpeedPatch)),
            new AttributedPatch(typeof(MillingSpeedPatch)),
            new AttributedPatch(typeof(MechanicalRecoveryPatch)),
            new AttributedPatch(typeof(TargetDamagePatch)),
            new AttributedPatch(typeof(KnockbackPatch)),
            new AttributedPatch(typeof(AnimalHarvestYieldPatch)),
            new AttributedPatch(typeof(FishFilletYieldPatch)),
            new AttributedPatch(typeof(BloomeryCapacityPatch)),
            new AttributedPatch(typeof(FireclayBrickQuality.CraftingPatch)),
            new AttributedPatch(typeof(FireclayBrickQuality.RecoveryPatch)),
            new AttributedPatch(typeof(ClayVoxelYieldPatch)),
            new RegisteredPatch(nameof(ClayBrushPatch), ClayBrushPatch.Register),
            new RegisteredPatch(nameof(ClayBrushPreviewPatch), ClayBrushPreviewPatch.Register),
            new AttributedPatch(typeof(ClayFormingSpeedPatch)),
            new RegisteredPatch(nameof(ClayRecoveryPatch), ClayRecoveryPatch.Register),
            new RegisteredPatch(nameof(BloomeryFuelPatch), BloomeryFuelPatch.Register),
            new RegisteredPatch(nameof(FiringSpeedPatch), FiringSpeedPatch.Register),
            new AttributedPatch(typeof(ChiselMaterialPatch)),
            new RegisteredPatch(nameof(WorkpieceCoolingPatch), WorkpieceCoolingPatch.Register),
            new AttributedPatch(typeof(HotItemPatch)),
            new RegisteredPatch(nameof(CrockFreshnessPatch), CrockFreshnessPatch.Register),
            new RegisteredPatch(nameof(FoodConsumptionPatch), FoodConsumptionPatch.Register),
            new AttributedPatch(typeof(IntoxicationPatch)),
            new RegisteredPatch(nameof(CookedFoodPatch), CookedFoodPatch.Register),
            new AttributedPatch(typeof(AnimalBehaviorPatch)),
            new AttributedPatch(typeof(AnimalProvocationPatch)),
            new AttributedPatch(typeof(RoadSpeedPatch)),
            new AttributedPatch(typeof(SharpeningPatch)),
            new RegisteredPatch(nameof(QuenchModifierPatch), QuenchModifierPatch.Register),
            new RegisteredPatch(nameof(CapacityInventoryPatch), CapacityInventoryPatch.Register),
            new RegisteredPatch(nameof(HoneycombYieldPatch), HoneycombYieldPatch.Register),
            new AttributedPatch(typeof(PigmentUsePatch)),
        ];

        public override void Start(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            lock (_patchLock)
            {
                if (_registered)
                {
                    return;
                }

                if (_users == 0)
                {
                    Harmony owner = new(HARMONY_OWNER);
                    foreach (ITraitPatch patch in _traitPatches)
                    {
                        Apply(patch.Name, () => patch.Register(owner), api.Logger);
                    }
                }

                _users++;
                _registered = true;
            }
        }

        public override void AssetsFinalize(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            if (api.Side == EnumAppSide.Server)
            {
                TargetDamagePatch.InitializeTags(api);
                AnimalHarvestYieldPatch.InitializeTags(api);
                AnimalBehaviorPatch.InitializeTags(api);
            }
        }

        private static void Apply(string feature, Action install, ILogger logger)
        {
            try
            {
                install();
            }
            catch (Exception exception)
            {
                logger.Warning($"AttributesLib could not fully install {feature}. Other features will still load. {exception}");
            }
        }

        public override void Dispose()
        {
            lock (_patchLock)
            {
                if (_registered)
                {
                    _registered = false;
                    if (--_users == 0)
                    {
                        new Harmony(HARMONY_OWNER).UnpatchAll(HARMONY_OWNER);
                    }
                }
            }
            base.Dispose();
        }
    }
}
