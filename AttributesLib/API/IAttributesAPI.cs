using AttributesLib.Definitions;
using AttributesLib.Requirements;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace AttributesLib.API
{
    public interface IAttributesAPI
    {
        IAttributeDisplayService Displays { get; }
        IAttributeTransferService Transfers { get; }
        IProcessingService Processing { get; }
        IWorkpieceService Workpieces { get; }
        IStructureAttributeService Structures { get; }
        IMealAttributeService Meals { get; }
        IAttributeStackingService Stacking { get; }
        ICharacterEffectService CharacterEffects { get; }
        ModRequirementEvaluator Requirements { get; }
        AttributeRequirementEvaluator AttributeRequirements { get; }
        IAttributeInteractionRegistry InteractionRegistry { get; }
        IAttributeInteractionActionRegistry InteractionActions { get; }
        IAttributeInteractionService Interactions { get; }
        IAttributeRegistry Registry { get; }
        IAttributeSerializerRegistry Serializers { get; }
        IAttributeTransferHandlerRegistry TransferHandlers { get; }
        ICharacterAttributeStore GetCharacterStore(Entity entity);
        IAttributeStore GetStore(ItemStack stack);
        IAttributeStore GetStore(Entity entity, AttributeSynchronization synchronization = AttributeSynchronization.Private);
        IAttributeStore GetStore(BlockEntity blockEntity);
        IAttributeStore GetStore(BlockPos position);
        IAttributeStore GetStore(ItemSlot slot);
        IAttributeStore GetWorldStore();
        bool ClearBlockAttributes(BlockPos position);
    }
}
