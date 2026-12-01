using AttributesLib.Definitions;

namespace AttributesLib.Transfers
{
    public sealed record AttributeTransferMapping<T>(AttributeDefinition<T> Input, AttributeDefinition<T> Output, AttributeTransferPolicy Policy);
}
