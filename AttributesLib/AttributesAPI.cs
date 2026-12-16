using System;

using AttributesLib.API;
using AttributesLib.Behaviors;
using AttributesLib.Definitions;
using AttributesLib.Effects;
using AttributesLib.Interactions;
using AttributesLib.Presentation;
using AttributesLib.Processing;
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
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace AttributesLib
{
    internal sealed class AttributesAPI : IAttributesAPI
    {
        internal const string MOD_PREFIX = "attributeslib";
        private const string WORLD_STORAGE_KEY = MOD_PREFIX + ":worlddata";
        private readonly ICoreAPI _api;
        private readonly ChunkAttributeStorage _chunkStorage = new();
        private readonly ClientBlockDisplayStorage _blockDisplayStorage = new();
        private WorldAttributeStore? _worldStorage;

        private readonly AttributeInteractionRegistry _interactionRegistry = new();
        private readonly AttributeRegistry _registry = new();
        private readonly AttributeInteractionActionRegistry _actionRegistry = new();
        private readonly AttributeSerializerRegistry _serializers = new();
        private readonly AttributeTransferHandlerRegistry _transferHandlers = new();

        internal AttributeInteractionActionRegistry ActionRegistry => _actionRegistry;
        internal AttributeInteractionRegistry RegisteredInteractions => _interactionRegistry;

        private readonly AttributeDisplayService _displays;
        public IAttributeDisplayService Displays => _displays;
        internal AttributeDisplayService HoverDisplays => _displays;

        internal bool ShowExtraInfo => _api is ICoreClientAPI client && client.Settings.Bool.Get("extendedDebugInfo", false);
        public IAttributeInteractionService Interactions { get; }
        public IAttributeInteractionRegistry InteractionRegistry => _interactionRegistry;
        public IAttributeRegistry Registry => _registry;
        public IAttributeInteractionActionRegistry InteractionActions => _actionRegistry;
        public IAttributeSerializerRegistry Serializers => _serializers;
        public IAttributeTransferHandlerRegistry TransferHandlers => _transferHandlers;

        public ModRequirementEvaluator Requirements { get; }
        public AttributeRequirementEvaluator AttributeRequirements { get; }
        public IAttributeTransferService Transfers { get; }
        public IProcessingService Processing { get; }
        public IWorkpieceService Workpieces { get; }
        public IStructureAttributeService Structures { get; }
        public IMealAttributeService Meals { get; }
        public IAttributeStackingService Stacking { get; }
        public ICharacterEffectService CharacterEffects { get; }
        public AttributesAPI(ICoreAPI api)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _displays = new(_registry, key => Lang.GetIfExists(key), message => api.Logger.Warning(message));
            BuiltInSerializers.Register(_serializers);
            BuiltInTransferHandlers.Register(_transferHandlers);
            CharacterEffects = new CharacterEffectService(api);
            BuiltInInteractionActions.Register(_actionRegistry, _registry, GetStore, api.Side, CharacterEffects);
            Requirements = new(api);
            AttributeRequirements = new(_registry, Requirements);
            Interactions = new AttributeInteractionService(_interactionRegistry, AttributeRequirements, api.Side);
            Transfers = new AttributeTransferService(_registry, _transferHandlers);
            Stacking = new AttributeStackingService(_registry, _serializers);
            Processing = new ProcessingService(Transfers, GetStore);
            Workpieces = new WorkpieceService(_registry, Processing);
            Structures = new StructureAttributeService(api, this);
            Meals = new MealAttributeService(Transfers, GetStore);
        }

        public ICharacterAttributeStore GetCharacterStore(Entity entity)
        {
            ArgumentNullException.ThrowIfNull(entity);
            return new CharacterAttributeStore(entity);
        }

        public IAttributeStore GetStore(ItemStack stack)
        {
            ArgumentNullException.ThrowIfNull(stack, nameof(stack));
            return new ItemStackAttributeStore(_registry, _serializers, stack);
        }

        public IAttributeStore GetStore(Entity entity, AttributeSynchronization synchronization = AttributeSynchronization.Private)
        {
            ArgumentNullException.ThrowIfNull(entity, nameof(entity));
            return new EntityAttributeStore(_registry, _serializers, entity, synchronization);
        }

        public IAttributeStore GetStore(BlockEntity blockEntity)
        {
            ArgumentNullException.ThrowIfNull(blockEntity, nameof(blockEntity));
            BlockEntityAttributeBehavior? behavior = blockEntity.GetBehavior<BlockEntityAttributeBehavior>() ?? throw new InvalidOperationException("This block entity does not support AttributesLib storage.");
            return new BlockEntityAttributeStore(_registry, _serializers, behavior);
        }

        public IAttributeStore GetStore(BlockPos position)
        {
            ArgumentNullException.ThrowIfNull(position, nameof(position));
            RequireServer();
            BlockPos captured = position.Copy();
            IBlockAccessor accessor = _api.World.BlockAccessor;
            IWorldChunk chunk = accessor.GetChunkAtBlockPos(captured) ?? throw new InvalidOperationException("Cannot access an unloaded block.");

            Block block = accessor.GetBlock(captured);
            if (block.BlockId == 0 || block.Code is null)
            {
                throw new InvalidOperationException("Cannot create an attribute store for air.");
            }

            _chunkStorage.ObserveBlock(chunk, PositionKey(captured), block.Code.ToString());
            return new BlockAttributeStore(_registry, _serializers, _chunkStorage, chunk, PositionKey(captured), block.Code.ToString(), () => ReferenceEquals(accessor.GetChunkAtBlockPos(captured), chunk) ? accessor.GetBlock(captured) : null);
        }

        internal IAttributeStore? GetSavedBlockEntityStore(ITreeAttribute tree)
        {
            return tree[BlockEntityAttributeBehavior.STORAGE_KEY] is ITreeAttribute saved
                ? new TreeAttributeStore(_registry, _serializers, saved, AttributeTarget.BlockEntity)
                : null;
        }

        public IAttributeStore GetStore(ItemSlot slot)
        {
            ArgumentNullException.ThrowIfNull(slot);
            return new ItemSlotAttributeStore(_registry, _serializers, slot);
        }

        internal IAttributeStore GetBlockDefinitionDisplayStore(Block block, BlockPos position)
        {
            // WorldChunk moddata is included in the vanilla chunk packet. Do not request/resend chunks or read any server-only moddata for a tooltip.
            IWorldChunk? chunk = _api.World.BlockAccessor.GetChunkAtBlockPos(position);
            return new BlockDefinitionDisplayStore(_registry, _serializers, block, _blockDisplayStorage.Read(chunk, position, block));
        }

        public IAttributeStore GetWorldStore()
        {
            ICoreServerAPI server = RequireServer();
            if (_worldStorage is null)
            {
                ISaveGame save = server.WorldManager.SaveGame ?? throw new InvalidOperationException("No world save is available.");
                _worldStorage = new WorldAttributeStore(_registry, _serializers, AttributeTreePersistence.Decode(save.GetData(WORLD_STORAGE_KEY)), bytes => save.StoreData(WORLD_STORAGE_KEY, bytes));
            }

            return _worldStorage;
        }

        public bool ClearBlockAttributes(BlockPos position)
        {
            ArgumentNullException.ThrowIfNull(position);
            RequireServer();
            IWorldChunk chunk = _api.World.BlockAccessor.GetChunkAtBlockPos(position) ?? throw new InvalidOperationException("Cannot clear attributes in an unloaded chunk.");
            return _chunkStorage.Clear(chunk, PositionKey(position));
        }

        private ICoreServerAPI RequireServer() => _api as ICoreServerAPI ?? throw new InvalidOperationException("Persistent block and world stores are server-side only.");

        private static string PositionKey(BlockPos position) => $"{position.dimension}:{position.X}:{position.Y}:{position.Z}";

        internal void LockRegistries()
        {
            _registry.Lock();
            _displays.Lock();
            _interactionRegistry.Lock();
            _actionRegistry.Lock();
        }
    }
}
