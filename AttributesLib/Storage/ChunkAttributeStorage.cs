using System.Runtime.CompilerServices;

using AttributesLib.Definitions;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal sealed class ChunkAttributeStorage
    {
        internal const string STORAGE_KEY = "attributeslib:blockdata";
        private readonly ConditionalWeakTable<IWorldChunk, ChunkAttributeData> _chunks = [];

        public static TreeAttribute Load(IWorldChunk chunk) => AttributeTreePersistence.Decode(chunk.GetModdata(STORAGE_KEY));

        public static void Save(IWorldChunk chunk, TreeAttribute tree)
        {
            if (tree.Count == 0)
            {
                chunk.RemoveModdata(STORAGE_KEY);
            }
            else
            {
                chunk.SetModdata(STORAGE_KEY, AttributeTreePersistence.Encode(tree));
            }

            chunk.MarkModified();
        }

        public ChunkAttributeData GetData(IWorldChunk chunk) => _chunks.GetValue(chunk, key => new ChunkAttributeData(Load(key)));

        public void ObserveBlock(IWorldChunk chunk, string positionKey, string blockCode)
        {
            if (!_chunks.TryGetValue(chunk, out ChunkAttributeData? data) && chunk.GetModdata(STORAGE_KEY) is null)
            {
                return;
            }

            data ??= GetData(chunk);
            ITreeAttribute? existing = data.GetBlockAttributes(positionKey);
            if (existing is not null && existing.GetString("blockCode") != blockCode)
            {
                Clear(chunk, positionKey);
            }
        }

        public bool Clear(IWorldChunk chunk, string positionKey)
        {
            TreeAttribute tree = GetData(chunk).Attributes;
            if (!tree.HasAttribute(positionKey))
            {
                return false;
            }

            tree.RemoveAttribute(positionKey);
            Save(chunk, tree);
            return true;
        }
    }
}