using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    internal static class FiringSpeedPatch
    {
        private const string SPEED_KEY = "cobbsclasses:firingSpeed";
        private const string IGNITION_KEY = "cobbsclasses:firingIgnition";
        private static readonly ConditionalWeakTable<BlockEntity, FiringCycle> _cycles = [];
        private static readonly AccessTools.FieldRef<BlockEntityBloomery, double> _bloomeryDeadline = AccessTools.FieldRefAccess<BlockEntityBloomery, double>("burningUntilTotalDays");
        private static readonly AccessTools.FieldRef<BlockEntityBloomery, double> _bloomeryStart = AccessTools.FieldRefAccess<BlockEntityBloomery, double>("burningStartTotalDays");
        private static readonly AccessTools.FieldRef<BlockEntityPitKiln, double> _pitDeadline = AccessTools.FieldRefAccess<BlockEntityPitKiln, double>("BurningUntilTotalHours");
        private static readonly AccessTools.FieldRef<BlockEntityBeeHiveKiln, BlockPos[]> _fuelPositions = AccessTools.FieldRefAccess<BlockEntityBeeHiveKiln, BlockPos[]>("particlePositions");
        private static readonly AccessTools.FieldRef<BlockEntityBeeHiveKiln, bool> _receivesHeat = AccessTools.FieldRefAccess<BlockEntityBeeHiveKiln, bool>("receivesHeat");

        internal static void Register(Harmony harmony)
        {
            foreach (Type patch in new[] { typeof(BloomeryIgnition), typeof(BloomeryRecovery), typeof(PitIgnition), typeof(PitInitialize), typeof(CoalIgnition), typeof(GroundIgnition), typeof(KilnProgress), typeof(KilnTick) })
            {
                harmony.CreateClassProcessor(patch).Patch();
            }

            foreach (Type type in new[] { typeof(BlockEntityCoalPile), typeof(BlockEntityGroundStorage), typeof(BlockEntityBeeHiveKiln) })
            {
                harmony.Patch(AccessTools.DeclaredMethod(type, nameof(BlockEntity.ToTreeAttributes)), postfix: new HarmonyMethod(typeof(FiringSpeedPatch), nameof(Save)));
                harmony.Patch(AccessTools.DeclaredMethod(type, nameof(BlockEntity.FromTreeAttributes)), postfix: new HarmonyMethod(typeof(FiringSpeedPatch), nameof(Load)));
            }
        }

        private static float Speed(EntityAgent? entity, string stat)
        {
            float factor = entity is EntityPlayer player ? player.Stats.GetBlended(stat) : 1f;
            return float.IsFinite(factor) ? Math.Clamp(factor, 0.05f, 100f) : 1f;
        }

        private static readonly AccessTools.FieldRef<BlockEntityCoalPile, double> _coalStart = AccessTools.FieldRefAccess<BlockEntityCoalPile, double>("burnStartTotalHours");
        private static readonly AccessTools.FieldRef<BlockEntityGroundStorage, double> _groundStart = AccessTools.FieldRefAccess<BlockEntityGroundStorage, double>("burnStartTotalHours");

        private static double FuelStart(BlockEntity entity) => entity switch
        {
            BlockEntityCoalPile coal => _coalStart(coal),
            BlockEntityGroundStorage storage => _groundStart(storage),
            _ => double.NegativeInfinity
        };

        private static bool IsBurning(BlockEntity? entity) => entity switch
        {
            BlockEntityCoalPile coal => coal.IsBurning,
            BlockEntityGroundStorage storage => storage.IsBurning,
            _ => false
        };

        private static BlockEntity? At(EntityAgent entity, BlockPos position) => entity.World.BlockAccessor.GetBlockEntity(position);

        [HarmonyPatch(typeof(BlockBloomery), nameof(BlockBloomery.OnTryIgniteBlockOver))]
        private static class BloomeryIgnition
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(EntityAgent __0, BlockPos __1, out BlockEntityBloomery? __state) => __state = __0.World.Side == EnumAppSide.Server && At(__0, __1) is BlockEntityBloomery { IsBurning: false } bloomery ? bloomery : null;

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(EntityAgent __0, BlockEntityBloomery? __state)
            {
                if (__state is not { IsBurning: true })
                {
                    return;
                }

                float speed = Speed(__0, PlayerStatCodes.BLOOMERY_SPEED_MUL);
                if (speed != 1f)
                {
                    double start = _bloomeryStart(__state);
                    _bloomeryDeadline(__state) = start + (_bloomeryDeadline(__state) - start) / speed;
                    __state.MarkDirty();
                }
            }
        }

        [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.OnBlockBroken))]
        private static class BloomeryRecovery
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(BlockEntityBloomery __instance, IPlayer? __0)
            {
                if (__instance.Api?.Side != EnumAppSide.Server || !__instance.IsBurning || __0?.Entity is not { } player)
                {
                    return;
                }

                float fraction = Math.Clamp(player.Stats.GetBlended(PlayerStatCodes.BLOOMERY_RECOVERY_AMOUNT) - 1f, 0f, 1f);
                ItemSlot ore = AccessTools.MethodDelegate<System.Func<BlockEntityBloomery, ItemSlot>>(AccessTools.PropertyGetter(typeof(BlockEntityBloomery), "OreSlot"))(__instance);
                if (fraction <= 0f || ore.Empty)
                {
                    return;
                }

                int count = GameMath.RoundRandom(__instance.Api.World.Rand, ore.StackSize * fraction);
                if (count > 0 && ore.TakeOut(count) is { } recovered)
                {
                    __instance.Api.World.SpawnItemEntity(recovered, __instance.Pos.ToVec3d().Add(0.5, 0.5, 0.5));
                }
            }
        }

        [HarmonyPatch(typeof(BlockEntityPitKiln), nameof(BlockEntityPitKiln.TryIgnite))]
        private static class PitIgnition
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(BlockEntityPitKiln __instance, IPlayer? __0, out bool __state) => __state = __instance.Api?.Side == EnumAppSide.Server && __0?.Entity is not null && !__instance.Lit;

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(BlockEntityPitKiln __instance, IPlayer? __0, bool __state)
            {
                if (!__state || !__instance.Lit)
                {
                    return;
                }

                float speed = Speed(__0?.Entity, PlayerStatCodes.POTTERY_SPEED_MUL);
                if (speed != 1f)
                {
                    double now = __instance.Api.World.Calendar.TotalHours;
                    _pitDeadline(__instance) = now + (_pitDeadline(__instance) - now) / speed;
                    __instance.MarkDirty();
                }
            }
        }

        [HarmonyPatch(typeof(BlockEntityPitKiln), nameof(BlockEntityPitKiln.Initialize))]
        private static class PitInitialize
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(BlockEntityPitKiln __instance, out double __state) => __state = __instance.Lit ? _pitDeadline(__instance) : 0d;

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(BlockEntityPitKiln __instance, ICoreAPI __0, double __state)
            {
                if (__0.Side == EnumAppSide.Server && __instance.Lit && __state > _pitDeadline(__instance))
                {
                    // Preserve the saved process
                    _pitDeadline(__instance) = __state;
                }
            }
        }

        private static void BeforeFuelIgnition(EntityAgent entity, BlockPos position, out BlockEntity? state)
        {
            state = entity.World.Side == EnumAppSide.Server ? At(entity, position) : null;
            if (IsBurning(state))
            {
                state = null;
            }
        }

        private static void AfterFuelIgnition(EntityAgent entity, BlockEntity? state)
        {
            if (state is null || !IsBurning(state))
            {
                return;
            }

            // Record all ignitions
            FiringCycle cycle = _cycles.GetOrCreateValue(state);
            cycle.Speed = Speed(entity, PlayerStatCodes.POTTERY_SPEED_MUL);
            cycle.Ignition = FuelStart(state);
            state.MarkDirty();
        }

        [HarmonyPatch(typeof(BlockCoalPile), nameof(BlockCoalPile.OnTryIgniteBlockOver))]
        private static class CoalIgnition
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(EntityAgent __0, BlockPos __1, out BlockEntity? __state) => BeforeFuelIgnition(__0, __1, out __state);

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(EntityAgent __0, BlockEntity? __state) => AfterFuelIgnition(__0, __state);
        }

        [HarmonyPatch(typeof(BlockGroundStorage), nameof(BlockGroundStorage.OnTryIgniteBlockOver))]
        private static class GroundIgnition
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(EntityAgent __0, BlockPos __1, out BlockEntity? __state) => BeforeFuelIgnition(__0, __1, out __state);

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(EntityAgent __0, BlockEntity? __state) => AfterFuelIgnition(__0, __state);
        }

        [HarmonyPatch(typeof(BlockEntityBeeHiveKiln), "UpdateGroundStorage")]
        private static class KilnProgress
        {
            [SuppressMessage("CodeQuality", "IDE0051")]
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(BlockEntityBeeHiveKiln __instance, ref float __0)
            {
                if (__instance.Api?.Side != EnumAppSide.Server)
                {
                    return;
                }

                if (!_cycles.TryGetValue(__instance, out FiringCycle? cycle))
                {
                    // Last required fuel starts the process
                    cycle = new FiringCycle();
                    foreach (BlockPos position in _fuelPositions(__instance))
                    {
                        BlockEntity? fuel = __instance.Api.World.BlockAccessor.GetBlockEntity(position.DownCopy());
                        if (IsBurning(fuel) && fuel is not null && FuelStart(fuel) >= cycle.Ignition)
                        {
                            cycle.Speed = _cycles.TryGetValue(fuel, out FiringCycle? ignition)
                                && ignition.Ignition == FuelStart(fuel) ? ignition.Speed : 1f;
                            cycle.Ignition = FuelStart(fuel);
                        }
                    }

                    _cycles.Add(__instance, cycle);
                    __instance.MarkDirty();
                }

                // Only scale finishing speed
                __0 *= cycle.Speed;
            }
        }

        [HarmonyPatch(typeof(BlockEntityBeeHiveKiln), "OnServerTick3s")]
        private static class KilnTick
        {
            [SuppressMessage("CodeQuality", "IDE0051")]
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(BlockEntityBeeHiveKiln __instance)
            {
                if (!_receivesHeat(__instance) && _cycles.Remove(__instance))
                {
                    __instance.MarkDirty();
                }
            }
        }

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Save(BlockEntity __instance, ITreeAttribute __0)
        {
            if (_cycles.TryGetValue(__instance, out FiringCycle? cycle)
                && (__instance is BlockEntityBeeHiveKiln || IsBurning(__instance)))
            {
                __0.SetFloat(SPEED_KEY, cycle.Speed);
                __0.SetDouble(IGNITION_KEY, cycle.Ignition);
            }
            else
            {
                __0.RemoveAttribute(SPEED_KEY);
                __0.RemoveAttribute(IGNITION_KEY);
            }
        }

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Load(BlockEntity __instance, ITreeAttribute __0)
        {
            _cycles.Remove(__instance);
            if (__0.HasAttribute(SPEED_KEY))
            {
                float speed = __0.GetFloat(SPEED_KEY, 1f);
                if (float.IsFinite(speed) && speed > 0f)
                {
                    _cycles.Add(__instance, new FiringCycle
                    {
                        Speed = Math.Clamp(speed, 0.05f, 100f),
                        Ignition = __0.GetDouble(IGNITION_KEY)
                    });
                }
            }
        }

        private sealed class FiringCycle
        {
            public float Speed = 1f;
            public double Ignition = double.NegativeInfinity;
        }
    }
}
