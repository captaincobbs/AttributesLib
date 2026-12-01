using System.IO;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal static class AttributeTreePersistence
    {
        internal static TreeAttribute Decode(byte[]? bytes)
        {
            TreeAttribute tree = new();
            if (bytes is null || bytes.Length == 0)
            {
                return tree;
            }

            using (MemoryStream stream = new(bytes, false))
            {
                using (BinaryReader reader = new(stream))
                {
                    tree.FromBytes(reader);
                    return tree;
                }
            }
        }

        internal static byte[] Encode(TreeAttribute tree)
        {
            using (MemoryStream stream = new())
            {
                using (BinaryWriter writer = new(stream))
                {
                    tree.ToBytes(writer);
                    writer.Flush();
                    return stream.ToArray();
                }
            }
        }
    }
}
