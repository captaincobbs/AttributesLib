using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

using Cairo;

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
        private const int COPY_LAYER_MODE = 3;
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
        private static readonly System.Func<BlockEntityClayForm, int, int> _nextLayer = AccessTools.MethodDelegate<System.Func<BlockEntityClayForm, int, int>>(AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), "NextNotMatchingRecipeLayer", [typeof(int)]));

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

        private static int CopyLayerIndex(EntityPlayer? player) => Math.Max(COPY_LAYER_MODE, MaximumMode(player));

        private static int ToActionMode(int menuIndex, EntityPlayer? player)
        {
            int copyIndex = CopyLayerIndex(player);
            if (menuIndex == copyIndex)
            {
                return COPY_LAYER_MODE;
            }

            return menuIndex >= COPY_LAYER_MODE && menuIndex < copyIndex ? menuIndex + 1 : menuIndex;
        }

        private static IEnumerable<CodeInstruction> PatchStroke(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo originalMode = AccessTools.DeclaredMethod(typeof(CollectibleObject), nameof(CollectibleObject.GetToolMode), [typeof(ItemSlot), typeof(IPlayer), typeof(BlockSelection)]);
            MethodInfo readActionMode = AccessTools.DeclaredMethod(typeof(ClayBrushPatch), nameof(ReadActionMode));
            List<CodeInstruction> body = [.. instructions];
            RequireMatches(body.Count(instruction => instruction.Calls(originalMode)), 1, "clay brush action mode");
            int modeCall = body.FindIndex(instruction => instruction.Calls(originalMode));
            body[modeCall].opcode = OpCodes.Call;
            body[modeCall].operand = readActionMode;

            MethodInfo originalAdd = AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), "OnAdd", _strokeParameters);
            MethodInfo originalRemove = AccessTools.DeclaredMethod(typeof(BlockEntityClayForm), "OnRemove", _strokeParameters);
            IEnumerable<CodeInstruction> addPatched = ReplaceCall(body, originalAdd,
                AccessTools.Method(typeof(ClayBrushPatch), nameof(Add)), OpCodes.Ldarg_1, "clay brush placement");
            return ReplaceCall(addPatched, originalRemove,
                AccessTools.Method(typeof(ClayBrushPatch), nameof(Remove)), OpCodes.Ldarg_1, "clay brush removal");
        }

        private static int ReadActionMode(CollectibleObject collectible, ItemSlot slot, IPlayer player, BlockSelection selection)
        {
            int mode = collectible.GetToolMode(slot, player, selection);
            return collectible is ItemClay ? ToActionMode(mode, player.Entity) : mode;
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
            __result = MaximumMode(player) == FIVE_WIDE_MODE
                ? [vanilla[0], vanilla[1], vanilla[2], .. modes, vanilla[COPY_LAYER_MODE]]
                : [vanilla[0], vanilla[1], vanilla[2], modes[0], vanilla[COPY_LAYER_MODE]];
        }

        private static SkillItem NewMode(ICoreClientAPI api, int width)
        {
            SkillItem mode = new()
            {
                Code = new AssetLocation("attributeslib", $"claybrush-{width}"),
                Name = Lang.Get("attributeslib:claybrush-name", width)
            };
            mode.WithIcon(api, (context, x, y, iconWidth, iconHeight, color) =>
                DrawBrushIcon(context, x, y, iconWidth, iconHeight, color, width));
            return mode;
        }

        private static void DrawBrushIcon(Context context, int x, int y, float iconWidth, float iconHeight, double[] color, int brushWidth)
        {
            double spacing = Math.Min(iconWidth, iconHeight) * 0.9 / brushWidth;
            double squareSize = spacing * 0.8;
            double gridSize = (brushWidth - 1) * spacing + squareSize;
            double left = x + (iconWidth - gridSize) / 2;
            double top = y + (iconHeight - gridSize) / 2;

            context.Save();
            try
            {
                context.SetSourceRGBA(color);
                context.NewPath();
                for (int row = 0; row < brushWidth; row++)
                {
                    for (int column = 0; column < brushWidth; column++)
                    {
                        context.Rectangle(left + column * spacing, top + row * spacing, squareSize, squareSize);
                    }
                }

                context.Fill();
            }
            finally
            {
                context.Restore();
            }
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
                __result = width - 1;
            }
            else if (__result == COPY_LAYER_MODE)
            {
                __result = CopyLayerIndex(__1?.Entity);
            }
        }

        private static void SaveToolMode(ItemSlot __0, IPlayer __1, ref int __3)
        {
            if (__0.Itemstack is not { } stack)
            {
                return;
            }

            int actionMode = ToActionMode(__3, __1?.Entity);
            if (IsAvailable(actionMode, __1?.Entity))
            {
                stack.Attributes.SetInt(BRUSH_ATTRIBUTE, actionMode);
            }
            else
            {
                stack.Attributes.RemoveAttribute(BRUSH_ATTRIBUTE);
            }

            __3 = VanillaMode(actionMode);
        }

        private static bool Add(BlockEntityClayForm form, int layer, Vec3i position, BlockFacing face, int mode, IPlayer player)
        {
            ItemSlot slot = player.InventoryManager.ActiveHotbarSlot;
            if (mode < MINIMUM_BRUSH_WIDTH || mode != GetSelectedWidth(slot, player.Entity))
            {
                return _onAdd(form, layer, position, face, VanillaMode(mode));
            }

            Vec3i center = GetPlacementCenter(form.Voxels, layer, position, face);
            return TryGetPlacementArea(form, layer, position, center, mode, out Cuboidi area) &&
                PlaceVoxels(form, area, slot, player.Entity);
        }

        internal static bool TryGetPreviewArea(BlockEntityClayForm form, Vec3i position, BlockFacing face, int width, bool removing,
            out Cuboidi area)
        {
            area = default!;
            if (form.SelectedRecipe is null || !form.CanWorkCurrent)
            {
                return false;
            }

            int layer = _nextLayer(form, 0);
            bool[,,] voxels = form.Voxels;
            if ((uint)layer >= (uint)voxels.GetLength(1))
            {
                return false;
            }

            Vec3i center = removing ? position : GetPlacementCenter(voxels, layer, position, face);
            return removing
                ? position.Y == layer && TryGetBrushArea(voxels, center, width, null, out area)
                : TryGetPlacementArea(form, layer, position, center, width, out area);
        }

        private static Vec3i GetPlacementCenter(bool[,,] voxels, int layer, Vec3i position, BlockFacing face)
        {
            if ((position.Y != layer || !face.IsVertical) && Contains(voxels, position) && voxels[position.X, position.Y, position.Z])
            {
                return position.AddCopy(face);
            }

            return position;
        }

        private static bool TryGetPlacementArea(BlockEntityClayForm form, int layer, Vec3i position, Vec3i center, int width, out Cuboidi area)
        {
            area = default!;
            bool[,,] voxels = form.Voxels;
            if ((uint)layer >= (uint)voxels.GetLength(1) || center.Y != layer)
            {
                return false;
            }

            Cuboidi bounds = _layerBounds(form, layer);
            return (ReferenceEquals(center, position) || _inBounds(form, center, bounds)) &&
                TryGetBrushArea(voxels, center, width, bounds, out area);
        }

        private static bool TryGetBrushArea(bool[,,] voxels, Vec3i center, int width, Cuboidi? bounds, out Cuboidi area)
        {
            int start = -(width / 2);
            int end = start + width - 1;
            int minX = Math.Max(center.X + start, Math.Max(0, bounds?.X1 ?? 0));
            int maxX = Math.Min(center.X + end, Math.Min(voxels.GetLength(0) - 1, bounds?.X2 ?? int.MaxValue));
            int minZ = Math.Max(center.Z + start, Math.Max(0, bounds?.Z1 ?? 0));
            int maxZ = Math.Min(center.Z + end, Math.Min(voxels.GetLength(2) - 1, bounds?.Z2 ?? int.MaxValue));
            area = minX <= maxX && minZ <= maxZ ? new Cuboidi(minX, center.Y, minZ, maxX, center.Y, maxZ) : default!;
            return area is not null;
        }

        private static bool PlaceVoxels(BlockEntityClayForm form, Cuboidi area, ItemSlot slot, EntityPlayer player)
        {
            bool changed = false;
            bool[,,] voxels = form.Voxels;
            int layer = area.Y1;
            for (int x = area.X1; x <= area.X2; x++)
            {
                for (int z = area.Z1; z <= area.Z2; z++)
                {
                    if (voxels[x, layer, z])
                    {
                        continue;
                    }

                    if (form.AvailableVoxels <= 0)
                    {
                        int refill = ClayVoxelYieldPatch.AdjustVoxelAmount(ClayVoxelYieldPatch.VANILLA_VOXELS, player);
                        if (refill <= 0 || slot.TakeOut(1) is null)
                        {
                            return changed;
                        }

                        slot.MarkDirty();
                        form.AvailableVoxels = refill;
                    }

                    form.AvailableVoxels--;
                    voxels[x, layer, z] = true;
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
