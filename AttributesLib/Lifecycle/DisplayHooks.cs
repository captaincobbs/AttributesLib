using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;

using AttributesLib.API;
using AttributesLib.Behaviors;
using AttributesLib.Definitions;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace AttributesLib.Lifecycle
{
    /// <summary>Client-only optional presentation hooks, independent of the processing patches.</summary>
    internal static class DisplayHooks
    {
        private const string HarmonyId = "attributeslib.display";
        private static readonly Lock gate = new();
        private static readonly HashSet<ICoreAPI> clients = new(ReferenceEqualityComparer.Instance);
        private static readonly HashSet<string> reported = new(StringComparer.Ordinal);

        internal static void Register(ICoreAPI api)
        {
            if (api.Side != EnumAppSide.Client)
            {
                return;
            }

            lock (gate)
            {
                if (!clients.Add(api) || clients.Count != 1)
                {
                    return;
                }

                TryPatch(api, typeof(ItemDescriptionPatch));
                TryPatch(api, typeof(WorldOverlayPatch));
            }
        }

        private static void TryPatch(ICoreAPI api, Type patch)
        {
            Harmony harmony = new(HarmonyId + "." + patch.Name);
            try
            {
                harmony.CreateClassProcessor(patch).Patch();
            }
            catch (Exception exception)
            {
                harmony.UnpatchAll(harmony.Id);
                api.Logger.Warning($"AttributesLib: {patch.Name} disabled: {exception.Message}");
            }
        }

        internal static void Unregister(ICoreAPI api)
        {
            lock (gate)
            {
                if (!clients.Remove(api) || clients.Count != 0)
                {
                    return;
                }

                foreach (Type patch in new[] { typeof(ItemDescriptionPatch), typeof(WorldOverlayPatch) })
                {
                    string id = HarmonyId + "." + patch.Name;
                    new Harmony(id).UnpatchAll(id);
                }

                reported.Clear();
            }
        }

        private static bool TryGet(IWorldAccessor? world, out AttributesAPI? attributes)
        {
            attributes = null;
            return world?.Side == EnumAppSide.Client && GameHooks.TryGet(world, out attributes) && attributes is not null;
        }

        private static void Report(IWorldAccessor world, string hook, Exception exception)
        {
            lock (gate)
            {
                if (reported.Add(hook))
                {
                    world.Logger.Warning($"AttributesLib: {hook} display failed: {exception.Message}");
                }
            }
        }

        internal static string Append(string? original, string? extra)
        {
            if (string.IsNullOrEmpty(extra))
            {
                return original ?? "";
            }

            return string.IsNullOrEmpty(original) ? extra : original.TrimEnd() + "\n" + extra;
        }

        [HarmonyPatch(typeof(ItemStack), nameof(ItemStack.GetDescription))]
        internal static class ItemDescriptionPatch
        {
            private static void Postfix(ItemStack __instance, IWorldAccessor __0, bool __2, ref string __result)
            {
                if (!TryGet(__0, out AttributesAPI? attributes) || attributes is null || __instance?.Collectible is null)
                {
                    return;
                }

                try
                {
                    __result = Append(__result, attributes.HoverDisplays.GetHoverText(true, __2 || attributes.ShowExtraInfo, attributes.GetStore(__instance)));
                }
                catch (Exception exception)
                {
                    Report(__0, "item", exception);
                }
            }
        }

        // Wrap the actual virtual calls from the HUD, not every Block/Entity subclass.
        // The original methods still execute exactly once, including mod overrides.
        [HarmonyPatch]
        internal static class WorldOverlayPatch
        {
            private static MethodBase TargetMethod()
            {
                Type type = AccessTools.TypeByName("Vintagestory.Client.NoObf.HudElementBlockAndEntityInfo") ?? throw new MissingMethodException("Block/entity information HUD is unavailable.");
                return AccessTools.Method(type, "ComposeBlockInfoHud") ?? throw new MissingMethodException(type.FullName, "ComposeBlockInfoHud");
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                MethodInfo block = AccessTools.Method(typeof(Block), nameof(Block.GetPlacedBlockInfo));
                MethodInfo entity = AccessTools.Method(typeof(Entity), nameof(Entity.GetInfoText));
                MethodInfo blockWrapper = AccessTools.Method(typeof(DisplayHooks), nameof(BlockInfo));
                MethodInfo entityWrapper = AccessTools.Method(typeof(DisplayHooks), nameof(EntityInfo));
                List<CodeInstruction> result = [];
                int blockCalls = 0;
                int entityCalls = 0;
                foreach (CodeInstruction instruction in instructions)
                {
                    if (instruction.Calls(block))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = blockWrapper;
                        blockCalls++;
                    }
                    else if (instruction.Calls(entity))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = entityWrapper;
                        entityCalls++;
                    }

                    result.Add(instruction);
                }

                if (blockCalls != 1 || entityCalls != 1)
                {
                    throw new InvalidOperationException("Expected one block and one entity HUD information call.");
                }

                return result;
            }
        }

        internal static string BlockInfo(Block block, IWorldAccessor world, BlockPos position, IPlayer player)
        {
            string original = block.GetPlacedBlockInfo(world, position, player);
            if (!TryGet(world, out AttributesAPI? attributes) || attributes is null || position is null || block.BlockId == 0)
            {
                return original;
            }

            try
            {
                IAttributeStore intrinsic = attributes.GetBlockDefinitionDisplayStore(block, position);
                BlockEntity? blockEntity = world.BlockAccessor.GetBlockEntity(position);
                string extra = blockEntity?.GetBehavior<BlockEntityAttributeBehavior>() is not null
                    ? attributes.HoverDisplays.GetHoverText(false, attributes.ShowExtraInfo, attributes.GetStore(blockEntity), intrinsic)
                    : attributes.HoverDisplays.GetHoverText(false, attributes.ShowExtraInfo, intrinsic);
                return Append(original, extra);
            }
            catch (Exception exception)
            {
                Report(world, "block", exception);
                return original;
            }
        }

        internal static string EntityInfo(Entity entity)
        {
            string original = entity.GetInfoText();
            if (!TryGet(entity.World, out AttributesAPI? attributes) || attributes is null)
            {
                return original;
            }

            try
            {
                return Append(original, attributes.HoverDisplays.GetHoverText(false, attributes.ShowExtraInfo,
                    attributes.GetStore(entity, AttributeSynchronization.Synchronized)));
            }
            catch (Exception exception)
            {
                Report(entity.World, "entity", exception);
                return original;
            }
        }
    }
}

