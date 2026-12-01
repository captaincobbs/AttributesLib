using AttributesLib.Definitions;

using Vintagestory.API.MathTools;

namespace AttributesLib.Processing
{
    public sealed record StructureComponent(BlockPos Position, double Weight = 1, AttributeTarget Target = AttributeTarget.Block);
}
