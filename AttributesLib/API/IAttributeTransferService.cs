using AttributesLib.Definitions;
using AttributesLib.Transfers;

namespace AttributesLib.API
{
    public interface IAttributeTransferService
    {
        bool Transfer<T>(AttributeDefinition<T> definition, AttributeTransferContext context);
        bool Transfer<T>(AttributeTransferMapping<T> mapping, AttributeTransferContext context);
        void TransferAll(AttributeTransferContext context);
    }
}