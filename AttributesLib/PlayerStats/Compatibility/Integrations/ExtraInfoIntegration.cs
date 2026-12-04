using System;
using System.Reflection;

using AttributesLib.PlayerStats.Effects;

using HarmonyLib;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace AttributesLib.PlayerStats.Compatibility.Integrations
{
    internal sealed class ExtraInfoIntegration : IModIntegration
    {
        private const string PREVIEW_TYPE = "ExtraInfo.Systems.ClayformingPlacementPreview.ClayformingPlacementPreviewPatch";

        public string ModId => "extrainfo";

        public void Register(ICoreAPI api, Harmony harmony)
        {
            if (api is not ICoreClientAPI clientApi)
            {
                return;
            }

            Type? preview = AccessTools.TypeByName(PREVIEW_TYPE);
            MethodInfo? target = preview is null ? null : AccessTools.DeclaredMethod(preview, "GetVoxelSize", [typeof(ItemClay), typeof(ItemSlot), typeof(IPlayer), typeof(BlockSelection)]);
            if (target?.ReturnType != typeof(Size2i))
            {
                throw new MissingMethodException(PREVIEW_TYPE, "GetVoxelSize");
            }

            if (Harmony.GetPatchInfo(target)?.Owners.Contains(harmony.Id) != true)
            {
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(ExtraInfoIntegration), nameof(UseLargeBrushSize)));
            }

            ClayBrushPreviewPatch.UseExternalRenderer(clientApi);
        }

        private static void UseLargeBrushSize(ItemSlot slot, IPlayer player, ref Size2i? __result)
        {
            int width = ClayBrushPatch.GetSelectedWidth(slot, player.Entity);
            if (width > 0)
            {
                __result = new Size2i(width, width);
            }
        }
    }
}
