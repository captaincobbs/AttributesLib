using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

using HarmonyLib;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Effects
{
    internal static class ClayBrushPreviewPatch
    {
        private const float VOXEL_SIZE = 1f / 16f;
        private static readonly ConditionalWeakTable<ICoreClientAPI, object> _externalRenderers = [];
        private static readonly Vec4f _outlineColor = new(0f, 1f, 1f, 1f);

        internal static void UseExternalRenderer(ICoreClientAPI api)
        {
            _externalRenderers.GetValue(api, _ => new object());
        }

        internal static void Register(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(SystemSelectedBlockOutline), "OnRenderFrame3DPost"),
                transpiler: new HarmonyMethod(typeof(ClayBrushPreviewPatch), nameof(PatchSelectionOutline)));
        }

        private static IEnumerable<CodeInstruction> PatchSelectionOutline(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo original = AccessTools.DeclaredMethod(typeof(Block), nameof(Block.GetInterface),
                [typeof(IWorldAccessor), typeof(BlockPos)], [typeof(ICustomSelectionBoxRender)]);
            MethodInfo replacement = AccessTools.DeclaredMethod(typeof(ClayBrushPreviewPatch), nameof(GetOutlineRenderer));
            List<CodeInstruction> body = [.. instructions];
            PlayerStatPatchUtilities.RequireMatches(body.Count(instruction => instruction.Calls(original)), 1, "clay brush selection outline");
            int interfaceCall = body.FindIndex(instruction => instruction.Calls(original));
            body[interfaceCall].opcode = OpCodes.Call;
            body[interfaceCall].operand = replacement;
            return body;
        }

        private static ICustomSelectionBoxRender? GetOutlineRenderer(Block block, IWorldAccessor world, BlockPos? position)
        {
            ICustomSelectionBoxRender? existing = block.GetInterface<ICustomSelectionBoxRender>(world, position);
            if (existing is not null || block is not BlockClayForm clayFormBlock ||
                world is not IClientWorldAccessor { Player: { } player } ||
                world.Api is not ICoreClientAPI api ||
                _externalRenderers.TryGetValue(api, out _) ||
                player.CurrentBlockSelection is not { Position: { } selectedPosition, Face: { } face } selection ||
                ClayBrushPatch.GetSelectedWidth(player.InventoryManager?.ActiveHotbarSlot, player.Entity) is not (> 0 and var width))
            {
                return existing;
            }

            IBlockAccessor blocks = world.BlockAccessor;
            if (blocks.GetBlockEntity(selectedPosition) is not BlockEntityClayForm form ||
                clayFormBlock.GetSelectionBoxes(blocks, selectedPosition) is not { } boxes ||
                (uint)selection.SelectionBoxIndex >= (uint)boxes.Length)
            {
                return null;
            }

            Cuboidf target = boxes[selection.SelectionBoxIndex];
            Vec3i voxel = new((int)(target.X1 / VOXEL_SIZE), (int)(target.Y1 / VOXEL_SIZE), (int)(target.Z1 / VOXEL_SIZE));
            bool removing = player.Entity.Controls.LeftMouseDown;
            return ClayBrushPatch.TryGetPreviewArea(form, voxel, face, width, removing, out Cuboidi area)
                ? new BrushOutline(area, 1.6f * api.Settings.Float["wireframethickness"])
                : null;
        }

        private sealed class BrushOutline(Cuboidi footprint, float thickness) : ICustomSelectionBoxRender
        {
            public void RenderSelectionBoxes(BlockSelection selection, RenderBoxDelegate renderBox)
            {
                Cuboidf voxel = new(0, footprint.Y1 * VOXEL_SIZE, 0, 0, (footprint.Y1 + 1) * VOXEL_SIZE, 0);
                for (int x = footprint.X1; x <= footprint.X2; x++)
                {
                    voxel.X1 = x * VOXEL_SIZE;
                    voxel.X2 = (x + 1) * VOXEL_SIZE;
                    for (int z = footprint.Z1; z <= footprint.Z2; z++)
                    {
                        voxel.Z1 = z * VOXEL_SIZE;
                        voxel.Z2 = (z + 1) * VOXEL_SIZE;
                        renderBox(voxel, thickness, _outlineColor);
                    }
                }
            }
        }
    }
}
