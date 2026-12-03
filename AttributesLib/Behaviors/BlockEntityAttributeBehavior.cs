using System;
using System.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Behaviors
{
    public sealed class BlockEntityAttributeBehavior : BlockEntityBehavior
    {
        internal const string STORAGE_KEY = "attributeslib";
        internal TreeAttribute Attributes { get; } = new();

        public BlockEntityAttributeBehavior(BlockEntity blockEntity) : base(blockEntity) { }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            ArgumentNullException.ThrowIfNull(tree, nameof(tree));
            base.ToTreeAttributes(tree);
            if (Attributes.Count > 0)
            {
                tree[STORAGE_KEY] = Attributes.Clone();
            }
            else
            {
                tree.RemoveAttribute(STORAGE_KEY);
            }
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
        {
            ArgumentNullException.ThrowIfNull(tree, nameof(tree));
            base.FromTreeAttributes(tree, world);
            foreach (string key in Attributes.Select(entry => entry.Key).ToArray())
            {
                Attributes.RemoveAttribute(key);
            }

            if (tree[STORAGE_KEY] is TreeAttribute stored)
            {
                Attributes.MergeTree(stored.Clone());
            }
        }
    }
}
