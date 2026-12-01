using System;

namespace AttributesLib.Definitions
{
    [Flags]
    public enum AttributeTarget
    {
        None = 0,

        ItemStack = 1 << 0,
        Entity = 1 << 1,
        Character = 1 << 2,
        BlockEntity = 1 << 3,
        Block = 1 << 4,
        World = 1 << 5,

        All = ItemStack | Entity | Character | BlockEntity | Block | World
    }
}