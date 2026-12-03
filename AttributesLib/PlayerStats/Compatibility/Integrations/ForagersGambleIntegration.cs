using System.Diagnostics.CodeAnalysis;

using HarmonyLib;

using Vintagestory.API.Common;

namespace AttributesLib.PlayerStats.Compatibility.Integrations
{
    internal sealed class ForagersGambleIntegration : IModIntegration
    {
        public string ModId => "foragersgamble";

        public void Register(ICoreAPI api, Harmony harmony)
        {
            if (api.Side != EnumAppSide.Client)
            {
                return;
            }

            OptionalPatchRegistrar registrar = new(api, harmony, ModId);
            registrar.Patch("ForagersGamble.Patches.DisplayGating", "HideNutrition", postfix: new(typeof(ForagersGambleIntegration), nameof(Nutrition)));
            registrar.Patch("ForagersGamble.Patches.DisplayGating", "HideCrafting", postfix: new(typeof(ForagersGambleIntegration), nameof(Crafting)));
            registrar.Patch("Patch_BlockMeal_GetContentNutritionFacts_Postfix", "Postfix", prefix: new(typeof(ForagersGambleIntegration), nameof(MealSafety)));
        }

        private static bool Reveals(EntityAgent? player, string stat) => player is EntityPlayer && player.Stats.GetBlended(stat) < 1f;

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Nutrition(EntityAgent __0, ref bool __result)
        {
            if (Reveals(__0, PlayerStatCodes.HIDE_NUTRITION_INFO))
            {
                __result = false;
            }
        }

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static void Crafting(EntityAgent __0, ref bool __result)
        {
            if (Reveals(__0, PlayerStatCodes.HIDE_CRAFTING_INFO))
            {
                __result = false;
            }
        }

        [SuppressMessage("Style", "IDE1006:Naming Styles")]
        private static bool MealSafety(EntityAgent __3) => !Reveals(__3, PlayerStatCodes.HIDE_MEAL_SAFETY);
    }
}
