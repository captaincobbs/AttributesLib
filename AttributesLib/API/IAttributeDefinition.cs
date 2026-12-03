using System;

using AttributesLib.Definitions;
using AttributesLib.Stacking;
using AttributesLib.Transfers;

namespace AttributesLib.API
{
    public interface IAttributeDefinition
    {
        string Code { get; }
        Type ValueType { get; }
        object? DefaultValue { get; }
        AttributeTarget Targets { get; }
        AttributeTransferPolicy TransferPolicy { get; }
        AttributeTransferPolicy GetTransferPolicy(AttributeTransferKind kind) => TransferPolicy;
        AttributeStackingPolicy StackingPolicy => AttributeStackingPolicy.RequireEqual;
        bool TryMergeStackValue(IAttributeStore destination, IAttributeStore source, IAttributeStore result, int destinationQuantity, int movedQuantity) => false;
        object? ReadRequirementValue(IAttributeStore store, bool useBaseValue);
        bool HasValue(IAttributeStore store)
        {
            ArgumentNullException.ThrowIfNull(store);
            return store.Contains(Code);
        }
        bool IsValid(object? value);
        bool TransferTo(IAttributeTransferService transfers, AttributeTransferContext context);
    }
}
