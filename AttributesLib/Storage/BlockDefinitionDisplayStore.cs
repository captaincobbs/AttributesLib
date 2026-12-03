using System;
using System.Runtime.CompilerServices;

using AttributesLib.API;
using AttributesLib.Definitions;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace AttributesLib.Storage
{
    /// <summary>Read-only copy of public chunk moddata and intrinsic block defaults.</summary>
    internal sealed class BlockDefinitionDisplayStore : TreeAttributeStore
    {
        private readonly Block _block;

        internal BlockDefinitionDisplayStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, Block block, ITreeAttribute? snapshot)
            : base(registry, serializers, () => snapshot, () => throw new InvalidOperationException("Display store is read-only."), AttributeTarget.Block)
        {
            this._block = block;
        }

        protected override JsonObject? GetDefinitionAttributes() => _block.Attributes;

        public override bool Remove(string code) => throw new InvalidOperationException("Display store is read-only.");
    }

    /// <summary>Decode already-received vanilla chunk moddata only when its payload changes.</summary>
    internal sealed class ClientBlockDisplayStorage
    {
        private sealed class Snapshot
        {
            public byte[]? Payload;
            public TreeAttribute? Tree;
        }

        private readonly ConditionalWeakTable<IWorldChunk, Snapshot> _snapshots = [];

        internal ITreeAttribute? Read(IWorldChunk? chunk, BlockPos position, Block block)
        {
            if (chunk is null || block.Code is null)
            {
                return null;
            }

            byte[]? payload = chunk.GetModdata(ChunkAttributeStorage.STORAGE_KEY);
            if (payload is null)
            {
                return null;
            }

            Snapshot snapshot = _snapshots.GetValue(chunk, _ => new Snapshot());
            lock (snapshot)
            {
                if (!ReferenceEquals(payload, snapshot.Payload))
                {
                    snapshot.Tree = AttributeTreePersistence.Decode(payload);
                    snapshot.Payload = payload;
                }

                string key = $"{position.dimension}:{position.X}:{position.Y}:{position.Z}";
                ITreeAttribute? entry = snapshot.Tree?.GetTreeAttribute(key);
                // Stale data from a different block type must not be displayed.
                return entry?.GetString("blockCode") == block.Code.ToString() ? entry!.Clone() : null;
            }
        }
    }
}
