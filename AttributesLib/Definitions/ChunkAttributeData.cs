using Vintagestory.API.Datastructures;

namespace AttributesLib.Definitions
{
    internal sealed class ChunkAttributeData
    {
        public TreeAttribute Attributes { get; }
        public ChunkAttributeData(TreeAttribute attributes)
        {
            Attributes = attributes;
        }

        public ITreeAttribute? GetBlockAttributes(string positionKey)
        {
            return Attributes.GetTreeAttribute(positionKey);
        }

        public ITreeAttribute GetOrCreateBlockAttributes(string positionKey)
        {
            ITreeAttribute? existing = GetBlockAttributes(positionKey);
            if (existing is not null)
            {
                return existing;
            }

            TreeAttribute created = new();
            Attributes[positionKey] = created;
            return created;
        }
    }
}