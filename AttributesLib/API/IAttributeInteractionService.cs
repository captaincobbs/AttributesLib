using AttributesLib.Interactions;

namespace AttributesLib.API
{
    public interface IAttributeInteractionService
    {
        AttributeInteractionResult Check(string code, AttributeInteractionContext context);
        AttributeInteractionResult TryExecute(string code, AttributeInteractionContext context);
        AttributeInteractionResult TryExecuteFirst(string trigger, AttributeInteractionContext context);
    }
}