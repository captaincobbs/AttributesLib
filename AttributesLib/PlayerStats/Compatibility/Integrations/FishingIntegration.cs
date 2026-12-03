using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

namespace AttributesLib.PlayerStats.Compatibility.Integrations
{
    internal sealed class FishingIntegration : IModIntegration
    {
        public string ModId => "ithaniaexpandedfishing";

        private const string TRAP_SPEED_KEY = "cobbsclasses:trapSpeed";
        private sealed class TrapState
        {
            public float Speed = 1f;
        }
        private static readonly ConditionalWeakTable<BlockEntity, TrapState> _traps = [];

        public void Register(ICoreAPI api, Harmony harmony)
        {
            OptionalPatchRegistrar registrar = new(api, harmony, ModId);
            const string trap = "IthaniaExpandedFishing.BlockEntities.BlockEntityFishTrap";
            registrar.Patch(trap, "OnInteract", transpiler: new(typeof(FishingIntegration), nameof(BaitTrap)));
            registrar.Patch(trap, "OnServerTick", transpiler: new(typeof(FishingIntegration), nameof(TrapTick)));
            registrar.Patch(trap, "ToTreeAttributes", postfix: new(typeof(FishingIntegration), nameof(SaveTrap)));
            registrar.Patch(trap, "FromTreeAttributes", postfix: new(typeof(FishingIntegration), nameof(LoadTrap)));
            registrar.Patch("IthaniaExpandedFishing.Common.Items.ItemFishNet", "TryPickupFish", transpiler: new(typeof(FishingIntegration), nameof(NetWear)));
            registrar.Patch("Vintagestory.GameContent.EntityBehaviorRightClickPickup", "OnInteract", prefix: new(typeof(FishingIntegration), nameof(BeginWormPickup)), finalizer: new(typeof(FishingIntegration), nameof(EndWormPickup)));
        }

        private static List<CodeInstruction> BaitTrap(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = [.. instructions];
            int matches = 0;
            for (int index = code.Count - 1; index >= 0; index--)
            {
                if (code[index].opcode == OpCodes.Stfld && code[index].operand is FieldInfo field && field.Name == "lastCatchHours")
                {
                    code.InsertRange(index + 1, [new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldarg_1), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FishingIntegration), nameof(RecordBait)))]);
                    matches++;
                }
            }

            return matches != 2 ? throw new InvalidOperationException("Expected two baiting timestamp writes.") : code;
        }

        private static void RecordBait(BlockEntity trap, IPlayer player)
        {
            if (player?.Entity?.World?.Side == EnumAppSide.Server)
            {
                _traps.GetOrCreateValue(trap).Speed = Math.Max(0.05f, player.Entity.Stats.GetBlended(PlayerStatCodes.FISH_TRAP_SPEED_MUL));
            }
        }

        private static List<CodeInstruction> TrapTick(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = [.. instructions];
            int index = code.FindIndex(instruction => instruction.opcode == OpCodes.Ldfld && instruction.operand is FieldInfo field && field.Name == "CatchIntervalHours");
            if (index < 0)
            {
                throw new InvalidOperationException("Expected fish trap interval not found.");
            }

            code.InsertRange(index + 1, [new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FishingIntegration), nameof(TrapInterval)))]);
            return code;
        }

        private static float TrapInterval(float original, BlockEntity trap) => _traps.TryGetValue(trap, out TrapState? state) ? original / Math.Max(0.05f, state.Speed) : original;

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void SaveTrap(BlockEntity __instance, ITreeAttribute __0)
        {
            if (_traps.TryGetValue(__instance, out TrapState? state))
            {
                PlayerEffectPersistence.WriteVersionedFloat(__0, TRAP_SPEED_KEY, state.Speed, 1f, 0.05f, float.MaxValue);
            }
        }

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void LoadTrap(BlockEntity __instance, ITreeAttribute __0) => _traps.GetOrCreateValue(__instance).Speed = PlayerEffectPersistence.ReadVersionedFloat(__0, TRAP_SPEED_KEY, 1f, 0.05f, float.MaxValue);

        private static List<CodeInstruction> NetWear(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = [.. instructions];
            int index = code.FindIndex(instruction => instruction.operand is MethodInfo method && method.Name == "DamageItem");
            if (index < 2 || code[index - 2].opcode != OpCodes.Ldc_I4_5 || code[index - 1].opcode != OpCodes.Ldc_I4_1)
            {
                throw new InvalidOperationException("Expected fishing net wear calculation not found.");
            }

            code.InsertRange(index - 1, [new CodeInstruction(OpCodes.Ldarg_2), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FishingIntegration), nameof(AdjustWear)))]);
            return code;
        }

        private static int AdjustWear(int original, EntityAgent player)
        {
            if (player is not EntityPlayer || player.World.Side != EnumAppSide.Server)
            {
                return original;
            }

            double amount = Math.Max(0d, original * (double)player.Stats.GetBlended(PlayerStatCodes.FISHING_DURABILITY_LOSS));
            return (int)Math.Floor(amount) + (player.World.Rand.NextDouble() < amount % 1d ? 1 : 0);
        }

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void BeginWormPickup(EntityBehavior __instance, EntityAgent __0, ref ItemStack ___collectedStack, out ItemStack? __state)
        {
            __state = null;
            if (__0 is not EntityPlayer player || player.World.Side != EnumAppSide.Server || __instance.entity.Code?.Domain != "ithaniaexpandedfishing" || __instance.entity.Code.Path.StartsWith("wormbin-", StringComparison.Ordinal) != true || ___collectedStack is null)
            {
                return;
            }

            float multiplier = player.Stats.GetBlended(PlayerStatCodes.WORM_YIELD_MUL);
            if (multiplier == 1f)
            {
                return;
            }

            __state = ___collectedStack;
            ___collectedStack = __state.Clone();
            double amount = Math.Max(1d, __state.StackSize * (double)multiplier);
            ___collectedStack.StackSize = (int)Math.Floor(amount) + (player.World.Rand.NextDouble() < amount % 1d ? 1 : 0);
        }

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void EndWormPickup(ref ItemStack ___collectedStack, ItemStack? __state)
        {
            if (__state is not null)
            {
                ___collectedStack = __state;
            }
        }
    }
}
