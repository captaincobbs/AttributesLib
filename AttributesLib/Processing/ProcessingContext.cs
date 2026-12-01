using System.Collections.Generic;

using Vintagestory.API.Common;

namespace AttributesLib.Processing
{
    public sealed record ProcessingInput(ItemStack Stack, int Quantity);
    public sealed record ProcessingContext(string Code, IReadOnlyList<ProcessingInput> Inputs, ItemStack Output);
}