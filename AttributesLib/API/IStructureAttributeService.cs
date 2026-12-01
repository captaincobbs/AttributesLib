using System.Collections.Generic;

using AttributesLib.Definitions;
using AttributesLib.Processing;
using AttributesLib.Transfers;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace AttributesLib.API
{
    public interface IStructureAttributeService
    {
        bool TryCollect(MultiblockStructure structure, BlockPos origin, out IReadOnlyList<StructureComponent> components);
        bool TryCollect(BlockEntity controller, out IReadOnlyList<StructureComponent> components);
        bool TryAggregate<T>(IEnumerable<StructureComponent> components, AttributeDefinition<T> definition, out T value, AttributeTransferPolicy policy = AttributeTransferPolicy.WeightedAverage);
        bool TryApply<T>(IEnumerable<StructureComponent> components, AttributeTransferMapping<T> mapping, IAttributeStore destination);
        bool TryApplyAll(IEnumerable<StructureComponent> components, IAttributeStore destination);
    }
}
