using System;
using System.IO;
using System.Linq;

using AttributesLib.API;
using AttributesLib.Behaviors;
using AttributesLib.Definitions;
using AttributesLib.Diagnostics;
using AttributesLib.Interactions;
using AttributesLib.Lifecycle;
using AttributesLib.Presentation;
using AttributesLib.Storage;

using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace AttributesLib
{
    public class AttributesLibModSystem : ModSystem
    {
        private AttributesAPI? _attributes;
        private ICoreServerAPI? _server;
        private ICoreAPI? _lifecycleApi;
        public IAttributesAPI? Attributes => _attributes ?? throw new InvalidOperationException("AttributesLib has not been initialized");

        public override double ExecuteOrder() => 0.1;
        public override void Start(ICoreAPI api)
        {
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
            foreach (IAsset asset in api.Assets.GetMany("config/attributes/", null)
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
            }

            api.Event.DidBreakBlock += OnPlayerBreakBlock;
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
            foreach (IAsset asset in api.Assets.GetMany("config/interactions/", null)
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
            foreach (IAsset asset in api.Assets.GetMany("config/attribute-displays/", null)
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