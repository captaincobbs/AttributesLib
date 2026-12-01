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
        private AttributesAPI? attributes;
        private ICoreServerAPI? server;
        private ICoreAPI? lifecycleApi;
        public IAttributesAPI? Attributes => attributes ?? throw new InvalidOperationException("AttributesLib has not been initialized");

        public override double ExecuteOrder() => 0.1;
        public override void Start(ICoreAPI api)
        {
            attributes = new AttributesAPI(api);
            api.RegisterBlockEntityBehaviorClass("AttributesLibStorage", typeof(BlockEntityAttributeBehavior));
        }

        public override void AssetsLoaded(ICoreAPI api)
        {
            if (attributes is null)
            {
                return;
            }

            JsonAttributeDefinitionLoader loader = new(attributes.Registry, attributes.Requirements, attributes.Displays);
            foreach (IAsset asset in api.Assets.GetMany("config/attributes/", null)
                .Where(asset => asset.Location.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(asset => asset.Location.ToString(), StringComparer.Ordinal))
            {
                loader.Load(asset.ToText(), asset.Location.Domain, message => api.Logger.Warning($"AttributesLib: {asset.Location}: {message}"));
            }
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            server = api;
            if (attributes is not null)
            {
                new AttributeDebugCommands(api, attributes).Register();
            }

            api.Event.DidBreakBlock += OnPlayerBreakBlock;
        }

        private void OnPlayerBreakBlock(IServerPlayer player, int oldBlockId, BlockSelection selection)
        {
            if (attributes is null || server is null || selection?.Position is null)
            {
                return;
            }

            IWorldChunk? chunk = server.World.BlockAccessor.GetChunkAtBlockPos(selection.Position);
            if (chunk?.GetModdata(ChunkAttributeStorage.StorageKey) is not null &&
                server.World.BlockAccessor.GetBlock(selection.Position).BlockId == 0)
            {
                try
                {
                    attributes.ClearBlockAttributes(selection.Position);
                }
                catch (Exception exception) when (exception is IOException or InvalidOperationException or ArgumentException)
                {
                    server.Logger.Warning($"AttributesLib: Could not clear block attributes at {selection.Position}: {exception.Message}");
                }
            }
        }

        private void LoadInteractions(ICoreAPI api)
        {
            if (attributes is null)
            {
                return;
            }

            JsonAttributeInteractionLoader loader = new(attributes.InteractionRegistry, attributes.ActionRegistry, attributes.Requirements);
            foreach (IAsset asset in api.Assets.GetMany("config/interactions/", null)
                .Where(asset => asset.Location.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(asset => asset.Location.ToString(), StringComparer.Ordinal))
            {
                loader.Load(asset.ToText(), asset.Location.Domain, message => api.Logger.Warning($"AttributesLib: {asset.Location}: {message}"));
            }
        }

        public override void AssetsFinalize(ICoreAPI api)
        {
            if (attributes is null)
            {
                return;
            }

            JsonAttributeDisplayLoader displayLoader = new(attributes.Displays, attributes.Requirements);
            foreach (IAsset asset in api.Assets.GetMany("config/attribute-displays/", null)
                .Where(asset => asset.Location.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(asset => asset.Location.ToString(), StringComparer.Ordinal))
            {
                displayLoader.Load(asset.ToText(), asset.Location.Domain, message => api.Logger.Warning($"AttributesLib: {asset.Location}: {message}"));
            }

            LoadInteractions(api);
            attributes.LockRegistries();
            lifecycleApi = api;
            GameHooks.Register(api, attributes);
            if (api.Side == EnumAppSide.Client)
            {
                DisplayHooks.Register(api);
            }
        }

        public override void Dispose()
        {
            server?.Event.DidBreakBlock -= OnPlayerBreakBlock;
            server = null;

            if (lifecycleApi is not null)
            {
                if (lifecycleApi.Side == EnumAppSide.Client)
                {
                    DisplayHooks.Unregister(lifecycleApi);
                }
                GameHooks.Unregister(lifecycleApi);
                lifecycleApi = null;
            }
            attributes = null;
            base.Dispose();
        }
    }
}