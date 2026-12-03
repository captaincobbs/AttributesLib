using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Storage;
using AttributesLib.Transfers;

using HarmonyLib;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace AttributesLib.Processing
{
    internal sealed class StructureAttributeService : IStructureAttributeService
    {
        private const int COMPONENT_LIMIT = 16384;
        private readonly ICoreAPI _api;
        private readonly IAttributesAPI _attributes;

        internal StructureAttributeService(ICoreAPI api, IAttributesAPI attributes)
        {
            this._api = api;
            this._attributes = attributes;
        }

        public bool TryCollect(MultiblockStructure structure, BlockPos origin, out IReadOnlyList<StructureComponent> components)
        {
            ArgumentNullException.ThrowIfNull(structure);
            ArgumentNullException.ThrowIfNull(origin);
            components = [];
            if (_api.Side != EnumAppSide.Server || structure.Offsets is null || structure.Offsets.Count == 0 || structure.Offsets.Count > COMPONENT_LIMIT)
            {
                return false;
            }

            try
            {
                if (structure.InCompleteBlockCount(_api.World, origin, null) != 0)
                {
                    return false;
                }
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            List<StructureComponent> collected = [];
            bool invalid = false;
            int matches = 0;
            structure.WalkMatchingBlocks(_api.World, origin, (block, position) =>
            {
                matches++;
                if (_api.World.BlockAccessor.GetChunkAtBlockPos(position) is null || collected.Count >= COMPONENT_LIMIT)
                {
                    invalid = true;
                    return;
                }

                if (block.BlockId != 0)
                {
                    // Native walker reuses its mutable position object.
                    collected.Add(new(position.Copy()));
                }
            });

            if (invalid || matches != structure.Offsets.Count || !ValidateComponents(collected, out List<StructureComponent>? validated))
            {
                return false;
            }

            components = validated.AsReadOnly();
            return true;
        }

        public bool TryCollect(BlockEntity controller, out IReadOnlyList<StructureComponent> components)
        {
            components = [];
            return controller is not BlockEntityBeeHiveKiln || !ReferenceEquals(controller.Api, _api)
                ? false
                : AccessTools.Field(typeof(BlockEntityBeeHiveKiln), "structure")?.GetValue(controller) is not MultiblockStructure structure
                ? false
                : TryCollect(structure, controller.Pos, out components);
        }

        internal static bool ValidateComponents(IEnumerable<StructureComponent> components, out List<StructureComponent> validated)
        {
            validated = [];
            if (components is null)
            {
                return false;
            }

            HashSet<(int Dimension, int X, int Y, int Z)> positions = [];
            foreach (StructureComponent component in components)
            {
                if (component?.Position is not BlockPos position || !double.IsFinite(component.Weight) || component.Weight <= 0 || component.Target is not (AttributeTarget.Block or AttributeTarget.BlockEntity) || validated.Count >= COMPONENT_LIMIT || !positions.Add((position.dimension, position.X, position.Y, position.Z)))
                {
                    validated.Clear();
                    return false;
                }

                validated.Add(component with { Position = position.Copy() });
            }

            return validated.Count > 0;
        }

        private bool TryInputs(IEnumerable<StructureComponent> components, out List<AttributeTransferInput> inputs)
        {
            inputs = [];
            if (_api.Side != EnumAppSide.Server || !ValidateComponents(components, out List<StructureComponent>? validated))
            {
                return false;
            }

            foreach (StructureComponent component in validated)
            {
                BlockPos position = component.Position;
                if (_api.World.BlockAccessor.GetChunkAtBlockPos(position) is null || _api.World.BlockAccessor.GetBlock(position).BlockId == 0)
                {
                    inputs.Clear();
                    return false;
                }

                IAttributeStore store;
                if (component.Target == AttributeTarget.BlockEntity)
                {
                    BlockEntity? entity = _api.World.BlockAccessor.GetBlockEntity(position);
                    if (entity?.GetBehavior<Behaviors.BlockEntityAttributeBehavior>() is null)
                    {
                        inputs.Clear();
                        return false;
                    }

                    store = _attributes.GetStore(entity);
                }
                else
                {
                    store = _attributes.GetStore(position);
                }

                inputs.Add(new(store, component.Weight));
            }

            return true;
        }

        public bool TryAggregate<T>(IEnumerable<StructureComponent> components, AttributeDefinition<T> definition, out T value, AttributeTransferPolicy policy = AttributeTransferPolicy.WeightedAverage)
        {
            ArgumentNullException.ThrowIfNull(definition);
            value = definition.DefaultValue;
            AttributeTarget target = (definition.Targets & AttributeTarget.Block) != 0 ? AttributeTarget.Block : AttributeTarget.BlockEntity;
            if ((definition.Targets & target) == 0 || policy == AttributeTransferPolicy.Custom || !TryInputs(components, out List<AttributeTransferInput>? inputs))
            {
                return false;
            }

            IAttributeStore result = new ScratchStore(_attributes.Registry, _attributes.Serializers, target);
            if (!_attributes.Transfers.Transfer(new AttributeTransferMapping<T>(definition, definition, policy), new AttributeTransferContext(inputs, result, AttributeTransferKind.Assembly)))
            {
                return false;
            }

            value = result.Get(definition);
            return true;
        }

        public bool TryApply<T>(IEnumerable<StructureComponent> components, AttributeTransferMapping<T> mapping, IAttributeStore destination)
        {
            ArgumentNullException.ThrowIfNull(mapping);
            ArgumentNullException.ThrowIfNull(destination);
            return TryInputs(components, out List<AttributeTransferInput>? inputs) && _attributes.Transfers.Transfer(mapping, new AttributeTransferContext(inputs, destination, AttributeTransferKind.Assembly));
        }

        public bool TryApplyAll(IEnumerable<StructureComponent> components, IAttributeStore destination)
        {
            ArgumentNullException.ThrowIfNull(destination);
            if (!TryInputs(components, out List<AttributeTransferInput>? inputs))
            {
                return false;
            }

            _attributes.Transfers.TransferAll(new AttributeTransferContext(inputs, destination, AttributeTransferKind.Assembly));
            return true;
        }

        private sealed class ScratchStore : TreeAttributeStore
        {
            internal ScratchStore(IAttributeRegistry registry, IAttributeSerializerRegistry serializers, AttributeTarget target) : base(registry, serializers, new TreeAttribute(), target) { }
        }
    }
}



