using System;

using AttributesLib.API;
using AttributesLib.Definitions;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal sealed class BlockAttributeStore : TreeAttributeStore
    {
        private const string OwnerKey = "blockCode";
        private readonly IWorldChunk chunk;
        private readonly ChunkAttributeStorage storage;
        private readonly string positionKey;
        private readonly Func<Block?> currentBlock;
        private readonly string blockCode;

        internal BlockAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, ChunkAttributeStorage storage, IWorldChunk chunk, string positionKey, string blockCode, Func<Block?> currentBlock)
            : base(registry, serializers, () => Read(storage, chunk, positionKey, blockCode, currentBlock), () => Create(storage, chunk, positionKey, blockCode, currentBlock), AttributeTarget.Block)
        {
            this.storage = storage;
            this.chunk = chunk;
            this.positionKey = positionKey;
            this.blockCode = blockCode;
            this.currentBlock = currentBlock;
        }

        private static Block RequireCurrent(string blockCode, Func<Block?> currentBlock)
        {
            Block? block = currentBlock();
            if (block?.Code?.ToString() != blockCode)
            {
                throw new InvalidOperationException("Block store is stale or the chunk is no longer loaded. Reacquire the store.");
            }

            return block!;
        }

        private static ITreeAttribute? Read(ChunkAttributeStorage storage, IWorldChunk chunk, string positionKey, string blockCode, Func<Block?> currentBlock)
        {
            RequireCurrent(blockCode, currentBlock);
            ITreeAttribute? tree = storage.GetData(chunk).GetBlockAttributes(positionKey);
            return tree?.GetString(OwnerKey) == blockCode ? tree : null;
        }

        private static ITreeAttribute Create(ChunkAttributeStorage storage, IWorldChunk chunk, string positionKey, string blockCode, Func<Block?> currentBlock)
        {
            ITreeAttribute? existing = Read(storage, chunk, positionKey, blockCode, currentBlock);
            if (existing is not null)
            {
                return existing;
            }

            TreeAttribute tree = new();
            tree.SetString(OwnerKey, blockCode);
            storage.GetData(chunk).Attributes[positionKey] = tree;
            return tree;
        }

        protected override JsonObject? GetDefinitionAttributes()
        {
            return RequireCurrent(blockCode, currentBlock).Attributes;
        }

        protected override void OnChanged(string code)
        {
            RequireCurrent(blockCode, currentBlock);
            TreeAttribute tree = storage.GetData(chunk).Attributes;
            if (tree.GetTreeAttribute(positionKey) is { Count: 1 } entry && entry.HasAttribute(OwnerKey))
            {
                tree.RemoveAttribute(positionKey);
            }

            storage.Save(chunk, tree);
        }
    }
}