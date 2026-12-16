using System;
using System.IO;
using System.Linq;

using AttributesLib.API;
using AttributesLib.Behaviors;
using AttributesLib.Definitions;
using AttributesLib.Diagnostics;
using AttributesLib.Effects;
using AttributesLib.Interactions;
using AttributesLib.Lifecycle;
using AttributesLib.Presentation;
using AttributesLib.Storage;

using RequirementLib;

using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace AttributesLib
{
    public class AttributesLibModSystem : ModSystem
    {
        private AttributesAPI? _attributes;
        private ICoreServerAPI? _server;
        private ICoreAPI? _lifecycleApi;
        private ICoreServerAPI? _effectServer;
        private CharacterEffectService? _characterEffects;
        private long _effectTickListener;
        public IAttributesAPI? Attributes => _attributes ?? throw new InvalidOperationException("AttributesLib has not been initialized");

        private const string DefinitionsPath = "config/attributes/";
        private const string InteractionsPath = "config/interactions/";
        private const string DisplaysPath = "config/attribute-displays/";

        public override double ExecuteOrder() => 0.1;
        public override void Start(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            RequirementLibModSystem requirementLibrary = api.ModLoader.GetModSystem<RequirementLibModSystem>();
            requirementLibrary.DeferAssetFiltering(DefinitionsPath);
            requirementLibrary.DeferAssetFiltering(InteractionsPath);
            requirementLibrary.DeferAssetFiltering(DisplaysPath);
            _attributes = new AttributesAPI(api);
            api.RegisterBlockEntityBehaviorClass("AttributesLibStorage", typeof(BlockEntityAttributeBehavior));
        }

        public override void AssetsLoaded(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);

            if (_attributes is null)
            {
                return;
            }

            JsonAttributeDefinitionLoader loader = new(_attributes.Registry, _attributes.Requirements, _attributes.Displays);
            foreach (IAsset asset in api.Assets.GetMany(DefinitionsPath, null)
                .Where(asset => asset.Location.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(asset => asset.Location.ToString(), StringComparer.Ordinal))
            {
                loader.Load(asset.ToText(), asset.Location.Domain, message => api.Logger.Warning($"AttributesLib: {asset.Location}: {message}"));
            }
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);

            _server = api;
            if (_attributes is not null)
            {
                new AttributeDebugCommands(api, _attributes).Register();
                _characterEffects = (CharacterEffectService)_attributes.CharacterEffects;
                _effectServer = api;
                api.Event.PlayerReady += RestoreCharacterEffects;
                api.Event.PlayerRespawn += RestoreCharacterEffects;
                _effectTickListener = api.Event.RegisterGameTickListener(ExpireCharacterEffects, 1000);
            }

            api.Event.DidBreakBlock += OnPlayerBreakBlock;
        }

        private void RestoreCharacterEffects(IServerPlayer player)
        {
            if (player?.Entity is { } entity)
            {
                _characterEffects?.Restore(entity);
                new CharacterAttributeStore(entity).SyncModifiersToClient();
            }
        }

        private void ExpireCharacterEffects(float deltaTime)
        {
            if (_effectServer is null || _characterEffects is null)
            {
                return;
            }

            foreach (IPlayer player in _effectServer.World.AllOnlinePlayers)
            {
                if (player.Entity is { } entity)
                {
                    _characterEffects.GetActive(entity);
                    new CharacterAttributeStore(entity).SyncModifiersToClient();
                }
            }
        }

        private void OnPlayerBreakBlock(IServerPlayer player, int oldBlockId, BlockSelection selection)
        {
            if (_attributes is null || _server is null || selection?.Position is null)
            {
                return;
            }

            IWorldChunk? chunk = _server.World.BlockAccessor.GetChunkAtBlockPos(selection.Position);
            if (chunk?.GetModdata(ChunkAttributeStorage.STORAGE_KEY) is not null &&
                _server.World.BlockAccessor.GetBlock(selection.Position).BlockId == 0)
            {
                try
                {
                    _attributes.ClearBlockAttributes(selection.Position);
                }
                catch (Exception exception) when (exception is IOException or InvalidOperationException or ArgumentException)
                {
                    _server.Logger.Warning($"AttributesLib: Could not clear block attributes at {selection.Position}: {exception.Message}");
                }
            }
        }

        private void LoadInteractions(ICoreAPI api)
        {
            if (_attributes is null)
            {
                return;
            }

            JsonAttributeInteractionLoader loader = new(_attributes.InteractionRegistry, _attributes.ActionRegistry, _attributes.Requirements);
            foreach (IAsset asset in api.Assets.GetMany(InteractionsPath, null)
                .Where(asset => asset.Location.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(asset => asset.Location.ToString(), StringComparer.Ordinal))
            {
                loader.Load(asset.ToText(), asset.Location.Domain, message => api.Logger.Warning($"AttributesLib: {asset.Location}: {message}"));
            }
        }

        public override void AssetsFinalize(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            if (_attributes is null)
            {
                return;
            }

            JsonAttributeDisplayLoader displayLoader = new(_attributes.Displays, _attributes.Requirements);
            foreach (IAsset asset in api.Assets.GetMany(DisplaysPath, null)
                .Where(asset => asset.Location.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(asset => asset.Location.ToString(), StringComparer.Ordinal))
            {
                displayLoader.Load(asset.ToText(), asset.Location.Domain, message => api.Logger.Warning($"AttributesLib: {asset.Location}: {message}"));
            }

            LoadInteractions(api);
            _attributes.LockRegistries();
            _lifecycleApi = api;
            GameHooks.Register(api, _attributes);
            if (api.Side == EnumAppSide.Client)
            {
                DisplayHooks.Register(api);
            }
        }

        public override void Dispose()
        {
            _server?.Event.DidBreakBlock -= OnPlayerBreakBlock;
            _server = null;
            if (_effectServer is not null)
            {
                _effectServer.Event.PlayerReady -= RestoreCharacterEffects;
                _effectServer.Event.PlayerRespawn -= RestoreCharacterEffects;
                _effectServer.Event.UnregisterGameTickListener(_effectTickListener);
                _effectServer = null;
                _characterEffects = null;
            }

            if (_lifecycleApi is not null)
            {
                if (_lifecycleApi.Side == EnumAppSide.Client)
                {
                    DisplayHooks.Unregister(_lifecycleApi);
                }
                GameHooks.Unregister(_lifecycleApi);
                _lifecycleApi = null;
            }
            _attributes = null;
            base.Dispose();
        }
    }
}
