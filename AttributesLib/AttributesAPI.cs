using System;

using AttributesLib.API;
using AttributesLib.Behaviors;
using AttributesLib.Definitions;
using AttributesLib.Interactions;
using AttributesLib.Processing;
using AttributesLib.Presentation;
using AttributesLib.Registry;
using AttributesLib.Requirements;
using AttributesLib.Serialization;
using AttributesLib.Stacking;
using AttributesLib.Storage;
using AttributesLib.Transfers;
using AttributesLib.Transfers.Handlers;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace AttributesLib
{
    internal sealed class AttributesAPI : IAttributesAPI
    {
        internal const string MOD_PREFIX = "attributeslib";
        private const string WORLD_STORAGE_KEY = MOD_PREFIX + ":worlddata";
        private readonly ICoreAPI api;
        private readonly ChunkAttributeStorage chunkStorage = new();
        private readonly ClientBlockDisplayStorage blockDisplayStorage = new();
        private WorldAttributeStore? worldStorage;

        private readonly AttributeInteractionRegistry interactionRegistry = new();
        private readonly AttributeRegistry registry = new();
        private readonly AttributeInteractionActionRegistry actionRegistry = new();
        private readonly AttributeSerializerRegistry serializers = new();
        private readonly AttributeTransferHandlerRegistry transferHandlers = new();

        internal AttributeInteractionActionRegistry ActionRegistry => actionRegistry;
        internal AttributeInteractionRegistry RegisteredInteractions => interactionRegistry;

        private readonly AttributeDisplayService displays;
        public IAttributeDisplayService Displays => displays;
        internal AttributeDisplayService HoverDisplays => displays;
        internal bool ShowExtraInfo => api is ICoreClientAPI client && client.Settings.Bool.Get("extendedDebugInfo", false);
        public IAttributeInteractionService Interactions { get; }
        public IAttributeInteractionRegistry InteractionRegistry => interactionRegistry;
        public IAttributeRegistry Registry => registry;
        public IAttributeInteractionActionRegistry InteractionActions => actionRegistry;
        public IAttributeSerializerRegistry Serializers => serializers;
        public IAttributeTransferHandlerRegistry TransferHandlers => transferHandlers;

        public ModRequirementEvaluator Requirements { get; }
        public AttributeRequirementEvaluator AttributeRequirements { get; }
        public IAttributeTransferService Transfers { get; }
        public IProcessingService Processing { get; }
        public IWorkpieceService Workpieces { get; }
        public IStructureAttributeService Structures { get; }
        public IMealAttributeService Meals { get; }
        public IAttributeStackingService Stacking { get; }
        public AttributesAPI(ICoreAPI api)
        {
            this.api = api ?? throw new ArgumentNullException(nameof(api));
            displays = new(registry, key => Lang.GetIfExists(key), message => api.Logger.Warning(message));
            BuiltInSerializers.Register(serializers);
            BuiltInTransferHandlers.Register(transferHandlers);
            BuiltInInteractionActions.Register(actionRegistry, registry, GetStore, api.Side);
            Requirements = new(api);
            AttributeRequirements = new(registry, Requirements);
            Interactions = new AttributeInteractionService(interactionRegistry, AttributeRequirements, api.Side);
            Transfers = new AttributeTransferService(registry, transferHandlers);
            Stacking = new AttributeStackingService(registry, serializers);
            Processing = new ProcessingService(Transfers, GetStore);
            Workpieces = new WorkpieceService(registry, Processing);
            Structures = new StructureAttributeService(api, this);
            Meals = new MealAttributeService(Transfers, GetStore);
        }

        public ICharacterAttributeStore GetCharacterStore(Entity entity)
        {
            ArgumentNullException.ThrowIfNull(entity);
            return new CharacterAttributeStore(entity.Stats);
        }

        public IAttributeStore GetStore(ItemStack stack)
        {
            ArgumentNullException.ThrowIfNull(stack, nameof(stack));
            return new ItemStackAttributeStore(registry, serializers, stack);
        }

        public IAttributeStore GetStore(Entity entity, AttributeSynchronization synchronization = AttributeSynchronization.Private)
        {
            ArgumentNullException.ThrowIfNull(entity, nameof(entity));
            return new EntityAttributeStore(registry, serializers, entity, synchronization);
        }

        public IAttributeStore GetStore(BlockEntity blockEntity)
        {
            ArgumentNullException.ThrowIfNull(blockEntity, nameof(blockEntity));
            BlockEntityAttributeBehavior? behavior = blockEntity.GetBehavior<BlockEntityAttributeBehavior>() ?? throw new InvalidOperationException("This block entity does not support AttributesLib storage.");
            return new BlockEntityAttributeStore(registry, serializers, behavior);
        }

        public IAttributeStore GetStore(BlockPos position)
        {
            ArgumentNullException.ThrowIfNull(position, nameof(position));
            RequireServer();
            BlockPos captured = position.Copy();
            IBlockAccessor accessor = api.World.BlockAccessor;
            IWorldChunk chunk = accessor.GetChunkAtBlockPos(captured) ?? throw new InvalidOperationException("Cannot access an unloaded block.");

            Block block = accessor.GetBlock(captured);
            if (block.BlockId == 0 || block.Code is null)
            {
                throw new InvalidOperationException("Cannot create an attribute store for air.");
            }

            chunkStorage.ObserveBlock(chunk, PositionKey(captured), block.Code.ToString());
            return new BlockAttributeStore(registry, serializers, chunkStorage, chunk, PositionKey(captured), block.Code.ToString(), () => ReferenceEquals(accessor.GetChunkAtBlockPos(captured), chunk) ? accessor.GetBlock(captured) : null);
        }

        public IAttributeStore GetStore(ItemSlot slot)
        {
            ArgumentNullException.ThrowIfNull(slot);
            return new ItemSlotAttributeStore(registry, serializers, slot);
        }

        internal IAttributeStore GetBlockDefinitionDisplayStore(Block block, BlockPos position)
        {
            // WorldChunk moddata is included in the vanilla chunk packet. Do not request/resend chunks or read any server-only moddata for a tooltip.
            IWorldChunk? chunk = api.World.BlockAccessor.GetChunkAtBlockPos(position);
            return new BlockDefinitionDisplayStore(registry, serializers, block, blockDisplayStorage.Read(chunk, position, block));
        }

        public IAttributeStore GetWorldStore()
        {
            ICoreServerAPI server = RequireServer();
            if (worldStorage is null)
            {
                ISaveGame save = server.WorldManager.SaveGame ?? throw new InvalidOperationException("No world save is available.");
                worldStorage = new WorldAttributeStore(registry, serializers, AttributeTreePersistence.Decode(save.GetData(WORLD_STORAGE_KEY)), bytes => save.StoreData(WORLD_STORAGE_KEY, bytes));
            }

            return worldStorage;
        }

        public bool ClearBlockAttributes(BlockPos position)
        {
            ArgumentNullException.ThrowIfNull(position);
            RequireServer();
            IWorldChunk chunk = api.World.BlockAccessor.GetChunkAtBlockPos(position) ?? throw new InvalidOperationException("Cannot clear attributes in an unloaded chunk.");
            return chunkStorage.Clear(chunk, PositionKey(position));
        }

        private ICoreServerAPI RequireServer()
        {
            return api as ICoreServerAPI ?? throw new InvalidOperationException("Persistent block and world stores are server-side only.");
        }

        private static string PositionKey(BlockPos position)
        {
            return $"{position.dimension}:{position.X}:{position.Y}:{position.Z}";
        }

        internal void LockRegistries()
        {
            registry.Lock();
            displays.Lock();
            interactionRegistry.Lock();
            actionRegistry.Lock();
        }
    }
}