using System.Reflection;

using AttributesLib.Definitions;
using AttributesLib.Extensions;
using AttributesLib.Registry;
using AttributesLib.Serialization;
using AttributesLib.Storage;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Tests
{
    internal sealed class WorldBlockStorageTests
    {
        private AttributeRegistry _registry = null!;
        private AttributeSerializerRegistry _serializers = null!;
        private AttributeDefinition<float> _quality = null!;

        [SetUp]
        public void Setup()
        {
            _registry = new();
            _serializers = new();
            BuiltInSerializers.Register(_serializers);
            _quality = new("test:quality", 1f, AttributeTarget.Block | AttributeTarget.World, AttributeTransferPolicy.Copy);
            _registry.Register(_quality);
        }

        [Test]
        public void WorldValuesAndModifiersPersistAcrossReload()
        {
            byte[]? saved = null;
            WorldAttributeStore store = new(_registry, _serializers, new TreeAttribute(), bytes => saved = bytes);
            Assert.Multiple(() =>
            {
                Assert.That(store.Get(_quality), Is.EqualTo(1f));
                Assert.That(saved, Is.Null);
            });
            store.Set(_quality, 2f);
            store.SetModifier(_quality, new("test:bonus", AttributeOperation.Multiply, 1.5f));
            WorldAttributeStore restored = new(_registry, _serializers, AttributeTreePersistence.Decode(saved), bytes => saved = bytes);
            Assert.That(restored.GetEffective(_quality), Is.EqualTo(3f));
            restored.Remove(_quality.Code);
            restored.RemoveModifier(_quality, "test:bonus");
            Assert.That(AttributeTreePersistence.Decode(saved).Count, Is.Zero);
        }

        [Test]
        public void PositionValuesAreIndependentAndSurviveChunkReload()
        {
            IWorldChunk chunk = DispatchProxy.Create<IWorldChunk, TestChunk>();
            TestChunk state = (TestChunk)(object)chunk;
            ChunkAttributeStorage storage = new();
            Block block = MakeBlock("stone", 1.25f);
            BlockAttributeStore first = new(_registry, _serializers, storage, chunk, "0:0:0:0", block.Code.ToString(), () => block);
            BlockAttributeStore second = new(_registry, _serializers, storage, chunk, "0:1:0:0", block.Code.ToString(), () => block);
            Assert.Multiple(() =>
            {
                Assert.That(first.Get(_quality), Is.EqualTo(1.25f));
                Assert.That(state.Bytes, Is.Null);
            });
            first.Set(_quality, 2f);
            second.Set(_quality, 3f);
            Assert.That(state.Modified, Is.EqualTo(2));
            ChunkAttributeStorage reloaded = new();
            BlockAttributeStore restored = new(_registry, _serializers, reloaded, chunk, "0:0:0:0", block.Code.ToString(), () => block);
            Assert.Multiple(() =>
            {
                Assert.That(restored.Get(_quality), Is.EqualTo(2f));
                Assert.That(second.Get(_quality), Is.EqualTo(3f));
            });
        }

        [Test]
        public void ReplacedBlocksDoNotInheritOldInstanceValues()
        {
            IWorldChunk chunk = DispatchProxy.Create<IWorldChunk, TestChunk>();
            ChunkAttributeStorage storage = new();
            Block? block = MakeBlock("stone", 1.25f);
            BlockAttributeStore oldStore = new(_registry, _serializers, storage, chunk, "position", block.Code.ToString(), () => block);
            oldStore.Set(_quality, 2f);
            block = MakeBlock("wood", 1.5f);
            Assert.Throws<InvalidOperationException>(() => oldStore.Get(_quality));
            BlockAttributeStore newStore = new(_registry, _serializers, storage, chunk, "position", block.Code.ToString(), () => block);
            Assert.That(newStore.Get(_quality), Is.EqualTo(1.5f));
            newStore.Set(_quality, 3f);
            Assert.That(newStore.Get(_quality), Is.EqualTo(3f));
            block = null;
            Assert.Throws<InvalidOperationException>(() => newStore.Set(_quality, 4f));
        }

        [Test]
        public void ClearingAndRemovingLastValueRemoveChunkPayload()
        {
            IWorldChunk chunk = DispatchProxy.Create<IWorldChunk, TestChunk>();
            TestChunk state = (TestChunk)(object)chunk;
            ChunkAttributeStorage storage = new();
            Block block = MakeBlock("stone", 1.25f);
            BlockAttributeStore store = new(_registry, _serializers, storage, chunk, "position", block.Code.ToString(), () => block);
            store.Set(_quality, 2f);
            Assert.Multiple(() =>
            {
                Assert.That(store.Remove(_quality.Code), Is.True);
                Assert.That(state.Bytes, Is.Null);
            });
            store.Set(_quality, 3f);
            Assert.That(storage.Clear(chunk, "position"), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(storage.Clear(chunk, "position"), Is.False);
                Assert.That(state.Bytes, Is.Null);
                Assert.That(store.Get(_quality), Is.EqualTo(1.25f));
            });
        }

        [Test]
        public void ObservedReplacementCannotResurrectOldValues()
        {
            IWorldChunk chunk = DispatchProxy.Create<IWorldChunk, TestChunk>();
            ChunkAttributeStorage storage = new();
            Block block = MakeBlock("stone", 1.25f);
            BlockAttributeStore store = new(_registry, _serializers, storage, chunk, "position", block.Code.ToString(), () => block);
            store.Set(_quality, 2f);
            storage.ObserveBlock(chunk, "position", "test:wood");
            Assert.Multiple(() =>
            {
                Assert.That(store.Get(_quality), Is.EqualTo(1.25f));
                Assert.That(((TestChunk)(object)chunk).Bytes, Is.Null);
            });
        }

        private static Block MakeBlock(string code, float inherited)
        {
            return new Block
            {
                Code = new AssetLocation("test", code),
                Attributes = new JsonObject(new JObject
                {
                    ["attributeslib"] = new JObject { ["test:quality"] = inherited }
                })
            };
        }

        internal sealed class TestChunk : DispatchProxy
        {
            public byte[]? Bytes { get; private set; }
            public int Modified { get; private set; }

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                switch (targetMethod?.Name)
                {
                    case "GetModdata":
                        return Bytes;
                    case "SetModdata":
                        Bytes = (byte[])args![1]!;
                        return null;
                    case "RemoveModdata":
                        Bytes = null;
                        return null;
                    case "MarkModified":
                        Modified++;
                        return null;
                    default:
                        throw new NotSupportedException(targetMethod?.Name);
                }
            }
        }
    }

}
