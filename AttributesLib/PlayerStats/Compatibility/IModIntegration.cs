using HarmonyLib;

using Vintagestory.API.Common;

namespace AttributesLib.PlayerStats.Compatibility
{
    internal interface IModIntegration
    {
        string ModId { get; }
        void Register(ICoreAPI api, Harmony harmony);
    }
}
