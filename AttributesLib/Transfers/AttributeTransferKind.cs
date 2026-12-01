namespace AttributesLib.Transfers
{
    public enum AttributeTransferKind
    {
        Generic,
        /// <summary>Ingredients become a new item.</summary>
        Crafting,
        /// <summary>Raw meat becomes cooked meat.</summary>
        Processing,
        /// <summary>A stack of prepared ingredients is divided.</summary>
        Splitting,
        /// <summary>Two stacks are combined.</summary>
        Merging,
        /// <summary>An item becomes a placed block.</summary>
        Placement,
        /// <summary>A placed block becomes an item.</summary>
        Breaking,
        /// <summary>An existing item is restored.</summary>
        Repair,
        /// <summary>One entity or object becomes another.</summary>
        Conversion,
        /// <summary>A placed block is consumed to make a structure, such as a Beehive Kiln</summary>
        Assembly,
        /// <summary>A placed block part of a structure is removed from the structure</summary>
        Disassembly
    }
}
