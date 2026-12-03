using System;
using System.Diagnostics.CodeAnalysis;

using HarmonyLib;

using Vintagestory.API.Common;

namespace AttributesLib.PlayerStats.Compatibility.Integrations
{
    internal sealed class FibercraftIntegration : IModIntegration
    {
        public string ModId => "spinningwheel";

        public void Register(ICoreAPI api, Harmony harmony)
        {
            OptionalPatchRegistrar registrar = new(api, harmony, ModId);
            registrar.Patch("SpinningWheel.BlockEntities.BlockEntitySpinningWheel", "OnSpinTick", prefix: new HarmonyMethod(typeof(FibercraftIntegration), nameof(SpinWheel)));
            registrar.Patch("SpinningWheel.BlockEntities.BlockEntityFlyShuttleLoom", "OnWeaveTick", prefix: new HarmonyMethod(typeof(FibercraftIntegration), nameof(Weave)));
            HarmonyMethod spindle = new(typeof(FibercraftIntegration), nameof(SpinSpindle));
            registrar.Patch("SpinningWheel.Items.ItemDropSpindle", "OnHeldInteractStep", prefix: spindle);
            registrar.Patch("SpinningWheel.Items.ItemDropSpindle", "OnHeldInteractStop", prefix: spindle);
        }

        private static float Speed(EntityAgent? player, string stat) => Math.Max(0.05f, player?.Stats?.GetBlended(stat) ?? 1f);

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void SpinWheel(ref float __0, EntityAgent? ___MountedBy) => __0 *= Speed(___MountedBy, PlayerStatCodes.SPINNING_WHEEL_SPEED_MUL);

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Weave(ref float __0, EntityAgent? ___MountedBy) => __0 *= Speed(___MountedBy, PlayerStatCodes.LOOM_SPEED_MUL);

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void SpinSpindle(ref float __0, EntityAgent __2) => __0 *= Speed(__2, PlayerStatCodes.SPINDLE_SPEED_MUL);
    }
}
