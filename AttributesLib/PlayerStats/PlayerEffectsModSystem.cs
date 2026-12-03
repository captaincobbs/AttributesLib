using System;
using System.Linq;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace AttributesLib.PlayerStats
{
    public sealed class PlayerEffectsModSystem : ModSystem
    {

        public override double ExecuteOrder() => 0.6;

        private DarkvisionRenderer? _darkvisionRenderer;
        private ICoreServerAPI? _serverAPI;

        public override void StartClientSide(ICoreClientAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            _darkvisionRenderer = new(api);
            api.Event.RegisterRenderer(_darkvisionRenderer, EnumRenderStage.Before, "attributeslib-darkvision");
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            _serverAPI = api;
            api.Event.PlayerReady += PlayerStatHandler.Refresh;
            api.Event.PlayerRespawn += PlayerStatHandler.Refresh;
            api.Event.PlayerSwitchGameMode += PlayerStatHandler.Refresh;
            api.Event.AfterActiveSlotChanged += OnActiveSlotChanged;
        }

        private static void OnActiveSlotChanged(IServerPlayer player, ActiveSlotChangeEventArgs slot) => PlayerStatHandler.Refresh(player);

        public override void Start(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            api.RegisterCollectibleBehaviorClass("CobbsToolTraits", typeof(ToolTraitBehavior));
            api.RegisterCollectibleBehaviorClass("AttributesLibToolTraits", typeof(ToolTraitBehavior));
        }

        public override void AssetsFinalize(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            if (api.Side != EnumAppSide.Server)
            {
                return;
            }

            TagSet toolTag = api.CollectibleTagRegistry.CreateTagSet(["tool"]);
            TagSet weaponTag = api.CollectibleTagRegistry.CreateTagSet(["weapon"]);

            foreach (Item item in api.World.Items)
            {
                if (item?.Code is null || item.CollectibleBehaviors.OfType<ToolTraitBehavior>().Any())
                {
                    continue;
                }

                if (!(item.Tool.HasValue || toolTag.IsFullyContainedIn(item.Tags) || weaponTag.IsFullyContainedIn(item.Tags)))
                {
                    continue;
                }

                ToolTraitBehavior behavior = new(item);
                bool isWeapon = weaponTag.IsFullyContainedIn(item.Tags);
                bool isTool = toolTag.IsFullyContainedIn(item.Tags) || (item.Tool.HasValue && !isWeapon);
                behavior.Initialize(JsonObject.FromJson("{}"));
                behavior.ConfigureDurabilityCategories(isTool, isWeapon);
                item.CollectibleBehaviors = [.. item.CollectibleBehaviors, behavior];
            }
        }

        public override void Dispose()
        {
            if (_serverAPI is not null)
            {
                _serverAPI.Event.PlayerReady -= PlayerStatHandler.Refresh;
                _serverAPI.Event.PlayerRespawn -= PlayerStatHandler.Refresh;
                _serverAPI.Event.PlayerSwitchGameMode -= PlayerStatHandler.Refresh;
                _serverAPI.Event.AfterActiveSlotChanged -= OnActiveSlotChanged;
                _serverAPI = null;
            }
            _darkvisionRenderer?.Dispose();
            _darkvisionRenderer = null;
            base.Dispose();
        }
    }
}
