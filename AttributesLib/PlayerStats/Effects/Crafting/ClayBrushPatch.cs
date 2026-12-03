using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

using HarmonyLib;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

using static AttributesLib.PlayerStats.PlayerStatPatchUtilities;

namespace AttributesLib.PlayerStats.Effects
{
    internal static class ClayBrushPatch
    {
        private const int VANILLA_MODE_COUNT = 4;
        private const int VANILLA_BRUSH_MODE = 2;
        private const int FOUR_WIDE_MODE = 4;
        private const int FIVE_WIDE_MODE = 5;
        private const int MINIMUM_BRUSH_WIDTH = 4;
        private const string BRUSH_ATTRIBUTE = "attributeslib:clayBrushMode";

        private static readonly ConditionalWeakTable<ItemClay, SkillItem[]> _brushTools = [];
        private static readonly Type[] _strokeParameters = [typeof(int), typeof(Vec3i), typeof(BlockFacing), typeof(int)];
        private static readonly Func<BlockEntityClayForm, int, Vec3i, BlockFacing, int, bool> _onAdd = AccessTools.MethodDelegate<Func<BlockEntityClayForm, int, Vec3i, BlockFacing, int, bool>>(AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), "OnAdd", _strokeParameters));
        private static readonly Func<BlockEntityClayForm, int, Vec3i, BlockFacing, int, bool> _onRemove = AccessTools.MethodDelegate<Func<BlockEntityClayForm, int, Vec3i, BlockFacing, int, bool>>(AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), "OnRemove", _strokeParameters));
        private static readonly System.Func<BlockEntityClayForm, int, Cuboidi> _layerBounds = AccessTools.MethodDelegate<System.Func<BlockEntityClayForm, int, Cuboidi>>(AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), "LayerBounds", [typeof(int)]));
        private static readonly System.Func<BlockEntityClayForm, Vec3i, Cuboidi, bool> _inBounds = AccessTools.MethodDelegate<System.Func<BlockEntityClayForm, Vec3i, Cuboidi, bool>>(AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), "InBounds", [typeof(Vec3i), typeof(Cuboidi)]));

        internal static void Register(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), nameof(BlockEntityClayForm.OnUseOver), [typeof(IPlayer), typeof(Vec3i), typeof(BlockFacing), typeof(bool)]),
                transpiler: new HarmonyMethod(typeof(ClayBrushPatch), nameof(PatchStroke)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(ItemClay), nameof(ItemClay.GetToolModes)), postfix: new HarmonyMethod(typeof(ClayBrushPatch), nameof(AddToolModes)) { priority = Priority.Last });
            harmony.Patch(AccessTools.DeclaredMethod(typeof(ItemClay), nameof(ItemClay.GetToolMode)), postfix: new HarmonyMethod(typeof(ClayBrushPatch), nameof(ReadToolMode)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(ItemClay), nameof(ItemClay.SetToolMode)), prefix: new HarmonyMethod(typeof(ClayBrushPatch), nameof(SaveToolMode)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(ItemClay), nameof(ItemClay.OnUnloaded)), postfix: new HarmonyMethod(typeof(ClayBrushPatch), nameof(DisposeToolModes)));
        }

        internal static int GetSelectedWidth(ItemSlot? slot, EntityPlayer? player)
        {
            if (slot?.Itemstack is not { Collectible: ItemClay } stack)
            {
                return 0;
            }

            int mode = stack.Attributes.GetInt(BRUSH_ATTRIBUTE, VANILLA_BRUSH_MODE);
            return IsAvailable(mode, player) ? mode : 0;
        }

        private static int MaximumMode(EntityPlayer? player)
        {
            float rank = player?.Stats is { } stats ? PlayerStatHooks.ReadStat(stats, PlayerStatCodes.CLAY_BRUSH_SIZE) - 1f : 0f;
            return rank >= 2f ? FIVE_WIDE_MODE : rank >= 1f ? FOUR_WIDE_MODE : VANILLA_BRUSH_MODE;
        }

        private static bool IsAvailable(int mode, EntityPlayer? player) => (mode is FOUR_WIDE_MODE or FIVE_WIDE_MODE) && mode <= MaximumMode(player);

        private static IEnumerable<CodeInstruction> PatchStroke(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo originalAdd = AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), "OnAdd", _strokeParameters);
            MethodInfo originalRemove = AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), "OnRemove", _strokeParameters);
            IEnumerable<CodeInstruction> addPatched = ReplaceCall(instructions, originalAdd,
                AccessTools.Method(typeof(ClayBrushPatch), nameof(Add)), OpCodes.Ldarg_1, "clay brush placement");
            return ReplaceCall(addPatched, originalRemove,
                AccessTools.Method(typeof(ClayBrushPatch), nameof(Remove)), OpCodes.Ldarg_1, "clay brush removal");
        }

        private static void AddToolModes(ItemClay __instance, IClientPlayer __1, ICoreAPI ___api, ref SkillItem[]? __result)
        {
            if (__result is not { Length: VANILLA_MODE_COUNT } vanilla || ___api is not ICoreClientAPI api || __1?.Entity is not { } player ||
                MaximumMode(player) < FOUR_WIDE_MODE)
            {
                return;
            }

            SkillItem[] modes = _brushTools.GetValue(__instance, _ =>
            [
                NewMode(api, FOUR_WIDE_MODE),
                NewMode(api, FIVE_WIDE_MODE)
            ]);
            __result = MaximumMode(player) == FIVE_WIDE_MODE ? [.. vanilla, .. modes] : [.. vanilla, modes[0]];
        }

        private static SkillItem NewMode(ICoreClientAPI api, int width)
        {
            SkillItem mode = new()
            {
                Code = new AssetLocation("attributeslib", $"claybrush-{width}"),
                Name = Lang.Get("attributeslib:claybrush-name", width)
            };
            mode.WithLetterIcon(api, $"{width}");
            return mode;
        }

        private static void DisposeToolModes(ItemClay __instance)
        {
            if (_brushTools.TryGetValue(__instance, out SkillItem[]? modes))
            {
                _brushTools.Remove(__instance);
                foreach (SkillItem mode in modes)
                {
                    mode.Dispose();
                }
            }
        }

        private static void ReadToolMode(ItemSlot __0, IPlayer __1, ref int __result)
        {
            if (__result == VANILLA_BRUSH_MODE && GetSelectedWidth(__0, __1?.Entity) is >= MINIMUM_BRUSH_WIDTH and var width)
            {
                __result = width;
            }
        }

        private static void SaveToolMode(ItemSlot __0, IPlayer __1, ref int __3)
        {
            if (__0.Itemstack is not { } stack)
            {
                return;
            }

            if (IsAvailable(__3, __1?.Entity))
            {
                stack.Attributes.SetInt(BRUSH_ATTRIBUTE, __3);
            }
            else
            {
                stack.Attributes.RemoveAttribute(BRUSH_ATTRIBUTE);
            }

            if (__3 is FOUR_WIDE_MODE or FIVE_WIDE_MODE)
            {
                __3 = VANILLA_BRUSH_MODE;
            }
        }

        private static bool Add(BlockEntityClayForm form, int layer, Vec3i position, BlockFacing face, int mode, IPlayer player)
        {
            ItemSlot slot = player.InventoryManager.ActiveHotbarSlot;
            if (mode < MINIMUM_BRUSH_WIDTH || mode != GetSelectedWidth(slot, player.Entity))
            {
                return _onAdd(form, layer, position, face, VanillaMode(mode));
            }

            bool[,,] voxels = form.Voxels;
            if ((uint)layer >= (uint)voxels.GetLength(1))
            {
                return false;
            }

            Cuboidi bounds = _layerBounds(form, layer);
            Vec3i center = position;
            if ((position.Y != layer || !face.IsVertical) && Contains(voxels, position) && voxels[position.X, position.Y, position.Z])
            {
                center = position.AddCopy(face);
                if (!_inBounds(form, center, bounds))
                {
                    return false;
                }
            }

            return center.Y == layer && PlaceVoxels(form, center, bounds, mode, slot, player.Entity);
        }

        private static bool PlaceVoxels(BlockEntityClayForm form, Vec3i center, Cuboidi bounds, int width, ItemSlot slot, EntityPlayer player)
        {
            bool changed = false;
            bool[,,] voxels = form.Voxels;
            int start = -(width / 2);
            int end = start + width;
            Vec3i candidate = center.Clone();
            for (int offsetX = start; offsetX < end; offsetX++)
            {
                candidate.X = center.X + offsetX;
                for (int offsetZ = start; offsetZ < end; offsetZ++)
                {
                    candidate.Z = center.Z + offsetZ;
                    if (!Contains(voxels, candidate) || !_inBounds(form, candidate, bounds) || voxels[candidate.X, candidate.Y, candidate.Z])
                    {
                        continue;
                    }

                    if (form.AvailableVoxels <= 0)
                    {
                        // Only refill at the start of a stroke, when the first eligible voxel needs clay.
                        if (changed || slot.TakeOut(1) is null)
                        {
                            return changed;
                        }

                        slot.MarkDirty();
                        form.AvailableVoxels += ClayVoxelYieldPatch.AdjustVoxelAmount(ClayVoxelYieldPatch.VANILLA_VOXELS, player);
                        if (form.AvailableVoxels <= 0)
                        {
                            return false;
                        }
                    }

                    form.AvailableVoxels--;
                    voxels[candidate.X, candidate.Y, candidate.Z] = true;
                    changed = true;
                }
            }

            return changed;
        }

        private static bool Remove(BlockEntityClayForm form, int layer, Vec3i position, BlockFacing face, int mode, IPlayer player)
        {
            int radius = mode >= MINIMUM_BRUSH_WIDTH && mode == GetSelectedWidth(player.InventoryManager.ActiveHotbarSlot, player.Entity)
                ? mode - 1
                : VanillaMode(mode);
            return _onRemove(form, layer, position, face, radius);
        }

        private static int VanillaMode(int mode) => mode is FOUR_WIDE_MODE or FIVE_WIDE_MODE ? VANILLA_BRUSH_MODE : mode;

        private static bool Contains(bool[,,] voxels, Vec3i position) => (uint)position.X < (uint)voxels.GetLength(0) &&
            (uint)position.Y < (uint)voxels.GetLength(1) && (uint)position.Z < (uint)voxels.GetLength(2);
    }
}
