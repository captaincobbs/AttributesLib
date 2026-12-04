using System;

using AttributesLib.API;
using AttributesLib.Definitions;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal sealed class BlockAttributeStore : TreeAttributeStore
    {
        private const string OWNER_KEY = "blockCode";
        private readonly IWorldChunk _chunk;
        private readonly ChunkAttributeStorage _storage;
        private readonly string _positionKey;
        private readonly Func<Block?> _currentBlock;
        private readonly string _blockCode;

        internal BlockAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, ChunkAttributeStorage storage, IWorldChunk chunk, string positionKey, string blockCode, Func<Block?> currentBlock)
            : base(registry, serializers, () => Read(storage, chunk, positionKey, blockCode, currentBlock), () => Create(storage, chunk, positionKey, blockCode, currentBlock), AttributeTarget.Block)
        {
            this._storage = storage;
            this._chunk = chunk;
            this._positionKey = positionKey;
            this._blockCode = blockCode;
            this._currentBlock = currentBlock;
        }

        private static Block RequireCurrent(string blockCode, Func<Block?> currentBlock)
        {
            Block? block = currentBlock();
            return block?.Code?.ToString() != blockCode
                ? throw new InvalidOperationException("Block store is stale or the chunk is no longer loaded. Reacquire the store.")
                : block!;
        }

        private static ITreeAttribute? Read(ChunkAttributeStorage storage, IWorldChunk chunk, string positionKey, string blockCode, Func<Block?> currentBlock)
        {
            RequireCurrent(blockCode, currentBlock);
            ITreeAttribute? tree = storage.GetData(chunk).GetBlockAttributes(positionKey);
            return tree?.GetString(OWNER_KEY) == blockCode ? tree : null;
        }

        private static ITreeAttribute Create(ChunkAttributeStorage storage, IWorldChunk chunk, string positionKey, string blockCode, Func<Block?> currentBlock)
        {
            ITreeAttribute? existing = Read(storage, chunk, positionKey, blockCode, currentBlock);
            if (existing is not null)
            {
                return existing;
            }

            TreeAttribute tree = new();
            tree.SetString(OWNER_KEY, blockCode);
            storage.GetData(chunk).Attributes[positionKey] = tree;
            return tree;
        }

        protected override JsonObject? GetDefinitionAttributes() => RequireCurrent(_blockCode, _currentBlock).Attributes;

        protected override void OnChanged(string code)
        {
            RequireCurrent(_blockCode, _currentBlock);
            TreeAttribute tree = _storage.GetData(_chunk).Attributes;
            if (tree.GetTreeAttribute(_positionKey) is { Count: 1 } entry && entry.HasAttribute(OWNER_KEY))
            {
                tree.RemoveAttribute(_positionKey);
            }

            ChunkAttributeStorage.Save(_chunk, tree);
        }
    }
}
