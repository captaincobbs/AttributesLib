using System;
using System.Threading;

using AttributesLib.PlayerStats.Compatibility.Integrations;

using HarmonyLib;

using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace AttributesLib.PlayerStats.Compatibility
{
    public sealed class PlayerEffectCompatibilitySystem : ModSystem
    {
        private const string HARMONY_OWNER = "attributeslib.player-effects.compatibility";
        private static readonly Lock _patchLock = new();
        private static int _activeSystems;
        private Harmony? _harmony;

        private readonly IModIntegration[] _serverIntegrations =
        [
            new GoldenCombsIntegration(),
            new CulinaryArtilleryIntegration()
        ];

        private readonly IModIntegration[] _clientIntegrations =
        [
            new ExtraInfoIntegration()
        ];

        private readonly IModIntegration[] _sharedIntegrations =
        [
            new ButcheringIntegration(),
            new GlassmakingIntegration(),
            new FibercraftIntegration(),
            new FootprintsIntegration(),
            new WoodworkingIntegration(),
            new StoneQuarryIntegration(),
            new FishingIntegration(),
            new TailorsDelightIntegration(),
            new AlchemyIntegration(),
            new ForagersGambleIntegration()
        ];

        public override void StartClientSide(ICoreClientAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            RegisterIntegrations(api);
        }

        public override void AssetsFinalize(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            if (api.Side == EnumAppSide.Server)
            {
                RegisterIntegrations(api);
            }
        }

        private void RegisterIntegrations(ICoreAPI api)
        {
            lock (_patchLock)
            {
                if (_harmony is not null)
                {
                    return;
                }

                _harmony = new Harmony(HARMONY_OWNER);
                _activeSystems++;
                foreach (IModIntegration integration in _sharedIntegrations)
                {
                    Register(api, integration);
                }

                if (api.Side == EnumAppSide.Server)
                {
                    foreach (IModIntegration integration in _serverIntegrations)
                    {
                        Register(api, integration);
                    }
                }
                else
                {
                    foreach (IModIntegration integration in _clientIntegrations)
                    {
                        Register(api, integration);
                    }
                }
            }
        }

        private void Register(ICoreAPI api, IModIntegration integration)
        {
            if (!api.ModLoader.IsModEnabled(integration.ModId))
            {
                return;
            }

            try
            {
                integration.Register(api, _harmony!);
            }
            catch (Exception exception)
            {
                api.Logger.Warning($"AttributesLib integration for {integration.ModId} could not load: {exception}");
            }
        }

        public override void Dispose()
        {
            lock (_patchLock)
            {
                if (_harmony is not null)
                {
                    _activeSystems--;
                    if (_activeSystems == 0)
                    {
                        _harmony.UnpatchAll(HARMONY_OWNER);
                    }

                    _harmony = null;
                }
            }

            base.Dispose();
        }
    }
}
