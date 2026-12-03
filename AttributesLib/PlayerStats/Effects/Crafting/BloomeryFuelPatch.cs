using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    internal static class BloomeryFuelPatch
    {
        private const string CREDIT_KEY = "cobbsclasses:bloomeryFuelCredit";
        private static readonly ConditionalWeakTable<BlockEntityBloomery, FuelCredit> _credits = [];
        private static readonly System.Func<BlockEntityBloomery, ItemSlot> _getFuelSlot = AccessTools.MethodDelegate<System.Func<BlockEntityBloomery, ItemSlot>>(AccessTools.PropertyGetter(typeof(BlockEntityBloomery), "FuelSlot"));

        internal static void Register(Harmony harmony)
        {
            foreach (Type patch in new[] { typeof(LoadFuel), typeof(Ignite), typeof(Save), typeof(Load), typeof(Smelt) })
            {
                harmony.CreateClassProcessor(patch).Patch();
            }
        }

        [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.TryAdd))]
        private static class LoadFuel
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Prefix(BlockEntityBloomery __instance, out int __state)
            {
                __state = _getFuelSlot(__instance).StackSize;
                if (__state == 0)
                {
                    _credits.Remove(__instance);
                }
            }

            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(BlockEntityBloomery __instance, IPlayer __0, int __state)
            {
                int added = _getFuelSlot(__instance).StackSize - __state;
                float extra = __0.Entity.Stats.GetBlended(PlayerStatCodes.BLOOMERY_FUEL_EFFICIENCY) - 1f;
                if (added > 0 && extra > 0f && float.IsFinite(extra))
                {
                    _credits.GetOrCreateValue(__instance).Amount += added * (double)extra;
                    __instance.MarkDirty();
                }
            }
        }

        [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.CanIgnite))]
        private static class Ignite
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> body = [.. instructions];
                MethodInfo getFuelSlot = AccessTools.PropertyGetter(typeof(BlockEntityBloomery), "FuelSlot");
                MethodInfo getStackSize = AccessTools.PropertyGetter(typeof(ItemSlot), nameof(ItemSlot.StackSize));
                int[] matches = [.. Enumerable.Range(0, body.Count - 3).Where(index => body[index].Calls(getFuelSlot) && body[index + 1].Calls(getStackSize) && body[index + 2].opcode == OpCodes.Conv_R4 && body[index + 3].opcode == OpCodes.Div)];
                RequireMatches(matches.Length, 1, "bloomery effective fuel");
                body.InsertRange(matches[0] + 3,
                [
                    new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Ignite), nameof(AddCredit)))
                ]);
                return body;
            }

            private static float AddCredit(float count, BlockEntityBloomery bloomery) => _credits.TryGetValue(bloomery, out FuelCredit? credit) ? (float)(count + credit.Amount) : count;
        }

        [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.ToTreeAttributes))]
        private static class Save
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(BlockEntityBloomery __instance, ITreeAttribute __0)
            {
                if (_getFuelSlot(__instance).StackSize > 0 && _credits.TryGetValue(__instance, out FuelCredit? credit))
                {
                    __0.SetDouble(CREDIT_KEY, credit.Amount);
                }
            }
        }

        [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.FromTreeAttributes))]
        private static class Load
        {
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(BlockEntityBloomery __instance, ITreeAttribute __0)
            {
                double amount = __0.GetDouble(CREDIT_KEY);
                if (amount > 0d && double.IsFinite(amount))
                {
                    _credits.GetOrCreateValue(__instance).Amount = amount;
                }
                else
                {
                    _credits.Remove(__instance);
                }
            }
        }

        [HarmonyPatch(typeof(BlockEntityBloomery), "DoSmelt")]
        private static class Smelt
        {
            [SuppressMessage("CodeQuality", "IDE0051")]
            [SuppressMessage("Style", "IDE1006:Naming Styles")]
            private static void Postfix(BlockEntityBloomery __instance)
            {
                if (_getFuelSlot(__instance).StackSize == 0)
                {
                    _credits.Remove(__instance);
                }
            }
        }

        private sealed class FuelCredit
        {
            public double Amount;
        }
    }
}
