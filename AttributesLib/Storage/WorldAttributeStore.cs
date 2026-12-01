using System;

using AttributesLib.API;
using AttributesLib.Definitions;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal sealed class WorldAttributeStore : TreeAttributeStore
    {
        private readonly TreeAttribute tree;
        private readonly Action<byte[]> save;

        internal WorldAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, TreeAttribute tree, Action<byte[]> save)
            : base(registry, serializers, tree, AttributeTarget.World)
        {
            this.tree = tree;
            this.save = save;
        }

        protected override void OnChanged(string code)
        {
            save(AttributeTreePersistence.Encode(tree));
        }
    }
}
