using System.Reflection;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Lifecycle;
using AttributesLib.Processing;
using AttributesLib.Transfers;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace AttributesLib.Tests
{
    internal sealed class FiringStructureTests
    {
        [TestCase(3, 4, 14, 12)]
        [TestCase(0, 4, 2, 0)]
        [TestCase(4, 4, 14, 0)]
        [TestCase(int.MaxValue, int.MaxValue, int.MaxValue, 0)]
        public void BloomeryUsesOnlyConsumedOre(int batches, int ratio, int available, int expected) => Assert.That(FiringHooks.ConsumedOre(batches, ratio, available), Is.EqualTo(expected));

        [Test]
        public void StructurePositionsAreCopiedAndDimensionAware()
        {
            BlockPos first = new(1, 2, 3, 0);
            BlockPos second = new(1, 2, 3, 1);
            Assert.That(StructureAttributeService.ValidateComponents([new(first), new(second)], out List<StructureComponent>? validated), Is.True);
            first.X = 99;
            Assert.Multiple(() =>
            {
                Assert.That(validated[0].Position.X, Is.EqualTo(1));
                Assert.That(StructureAttributeService.ValidateComponents([new(second), new(second.Copy())], out _), Is.False);
            });
        }

        [Test]
        public void InvalidComponentWeightsAndTargetsAreRejected()
        {
            BlockPos position = new(1, 2, 3, 0);
            Assert.Multiple(() =>
            {
                Assert.That(StructureAttributeService.ValidateComponents([new(position, double.NaN)], out _), Is.False);
                Assert.That(StructureAttributeService.ValidateComponents([new(position, 0)], out _), Is.False);
                Assert.That(StructureAttributeService.ValidateComponents([new(position, 1, AttributeTarget.ItemStack)], out _), Is.False);
            });
        }

        private static readonly int[] _expected = [1, 2];

        [Test]
        public void StructureAggregationAndMappedAssemblyUseActualBlockStores()
        {
            ICoreServerAPI api = DispatchProxy.Create<ICoreServerAPI, Stub>();
            IServerWorldAccessor world = DispatchProxy.Create<IServerWorldAccessor, Stub>();
            IModLoader loader = DispatchProxy.Create<IModLoader, Stub>();
            IBlockAccessor accessor = DispatchProxy.Create<IBlockAccessor, Stub>();
            IWorldChunk chunk = DispatchProxy.Create<IWorldChunk, WorldBlockStorageTests.TestChunk>();
            Block brick = new() { BlockId = 10, Code = new AssetLocation("test", "brick") };
            ((Stub)(object)api).Values["get_World"] = world;
            ((Stub)(object)api).Values["get_ModLoader"] = loader;
            ((Stub)(object)api).Values["get_Side"] = EnumAppSide.Server;
            ((Stub)(object)world).Values["get_BlockAccessor"] = accessor;
            ((Stub)(object)accessor).Values["GetChunkAtBlockPos"] = chunk;
            ((Stub)(object)accessor).Values["GetBlock"] = brick;
            ((Stub)(object)accessor).Values["GetBlockRaw"] = brick;
            AttributesAPI attributes = new(api);
            AttributeDefinition<float> quality = new("test:quality", 1f, AttributeTarget.Block, AttributeTransferPolicy.WeightedAverage);
            AttributeDefinition<float> efficiency = new("test:efficiency", 1f, AttributeTarget.ItemStack, AttributeTransferPolicy.Discard);
            attributes.Registry.Register(quality);
            attributes.Registry.Register(efficiency);
            BlockPos first = new(1, 2, 3, 0);
            BlockPos second = new(2, 2, 3, 0);
            attributes.GetStore(first).Set(quality, 1.4f);
            StructureComponent[] components = [new(first, 2), new(second)];
            float result = 0f;
            Assert.Multiple(() =>
            {
                Assert.That(attributes.Structures.TryAggregate(components, quality, out result), Is.True);
                Assert.That(result, Is.EqualTo(19f / 15f).Within(0.00001f));
            });
            IAttributeStore controller = attributes.GetStore(new ItemStack(new Item { ItemId = 1 }, 1));
            Assert.Multiple(() =>
            {
                Assert.That(attributes.Structures.TryApply(components, new AttributeTransferMapping<float>(quality, efficiency, AttributeTransferPolicy.WeightedAverage), controller), Is.True);
                Assert.That(controller.Get(efficiency), Is.EqualTo(result));
                Assert.That(attributes.GetStore(first).Get(quality), Is.EqualTo(1.4f));
            });
            AttributeDefinition<float> assemblyQuality = new("test:assembly", 1f, AttributeTarget.Block | AttributeTarget.ItemStack,
                AttributeTransferPolicy.Discard, transferPolicies: new Dictionary<AttributeTransferKind, AttributeTransferPolicy>
                {
                    [AttributeTransferKind.Assembly] = AttributeTransferPolicy.WeightedAverage
                });
            attributes.Registry.Register(assemblyQuality);
            attributes.GetStore(first).Set(assemblyQuality, 1.4f);
            Assert.Multiple(() =>
            {
                Assert.That(attributes.Structures.TryApplyAll(components, controller), Is.True);
                Assert.That(controller.Get(assemblyQuality), Is.EqualTo(result));
            });
            MultiblockStructure shape = new();
            shape.BlockNumbers.Add(brick.Code, 1);
            shape.Offsets.Add(new BlockOffsetAndNumber(0, 0, 0, 1));
            shape.Offsets.Add(new BlockOffsetAndNumber(1, 0, 0, 1));
            Assert.That(attributes.Structures.TryCollect(shape, first, out _), Is.False);
            shape.InitForUse(0);
            Assert.Multiple(() =>
            {
                Assert.That(attributes.Structures.TryCollect(shape, first, out IReadOnlyList<StructureComponent>? collected), Is.True);
                Assert.That(collected.Select(component => component.Position.X), Is.EqualTo(_expected));
                Assert.That(attributes.Structures.TryAggregate(collected, quality, out float shapeQuality), Is.True);
                Assert.That(shapeQuality, Is.EqualTo(1.2f).Within(0.00001f));
            });
            ((Stub)(object)accessor).Values["GetBlockRaw"] = new Block { BlockId = 0, Code = new AssetLocation("game", "air") };
            Assert.That(attributes.Structures.TryCollect(shape, first, out _), Is.False);
            ((Stub)(object)accessor).Values["GetBlockRaw"] = brick;
            ((Stub)(object)accessor).Values.Remove("GetChunkAtBlockPos");
            Assert.Multiple(() =>
            {
                Assert.That(attributes.Structures.TryCollect(shape, first, out _), Is.False);
                Assert.That(attributes.Structures.TryAggregate(components, quality, out _), Is.False);
            });
        }

        internal sealed class Stub : DispatchProxy
        {
            public Dictionary<string, object> Values { get; } = [];

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                return targetMethod is null
                    ? throw new InvalidOperationException()
                    : Values.TryGetValue(targetMethod.Name, out object? value)
                    ? value
                    : targetMethod.ReturnType == typeof(void) || !targetMethod.ReturnType.IsValueType ? null : Activator.CreateInstance(targetMethod.ReturnType);
            }
        }
    }



}
