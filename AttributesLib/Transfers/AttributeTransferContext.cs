using System.Collections.Generic;

using AttributesLib.API;

namespace AttributesLib.Transfers
{
    public sealed record AttributeTransferContext(IReadOnlyList<AttributeTransferInput> Inputs, IAttributeStore Destination, AttributeTransferKind Kind = AttributeTransferKind.Generic)
    {
        public string? ProcessingCode { get; init; }
    }
}