using System;

using AttributesLib.API;
using AttributesLib.Definitions;

using Vintagestory.API.Datastructures;

namespace AttributesLib.Storage
{
    internal sealed class WorldAttributeStore : TreeAttributeStore
    {
        private readonly TreeAttribute _tree;
        private readonly Action<byte[]> _save;

        internal WorldAttributeStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, TreeAttribute tree, Action<byte[]> save)
            : base(registry, serializers, tree, AttributeTarget.World)
        {
            this._tree = tree;
            this._save = save;
        }

        protected override void OnChanged(string code) => _save(AttributeTreePersistence.Encode(_tree));
    }
}
