using System.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Behaviors
{
    public sealed class BlockEntityAttributeBehavior : BlockEntityBehavior
    {
        private const string StorageKey = "attributeslib";
        internal TreeAttribute Attributes { get; } = new();

        public BlockEntityAttributeBehavior(BlockEntity blockEntity) : base(blockEntity) { }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            if (Attributes.Count > 0)
            {
                tree[StorageKey] = Attributes.Clone();
            }
            else
            {
                tree.RemoveAttribute(StorageKey);
            }
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
        {
            base.FromTreeAttributes(tree, world);
            foreach (string key in Attributes.Select(entry => entry.Key).ToArray())
            {
                Attributes.RemoveAttribute(key);
            }

            if (tree[StorageKey] is TreeAttribute stored)
            {
                Attributes.MergeTree(stored.Clone());
            }
        }
    }
}