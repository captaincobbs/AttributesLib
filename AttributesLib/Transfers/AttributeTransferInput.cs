using AttributesLib.API;

namespace AttributesLib.Transfers
{
    public sealed record AttributeTransferInput(IAttributeStore Store, double Weight = 1.0);
}
