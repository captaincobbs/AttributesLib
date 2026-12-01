using System;
using System.Collections.Generic;
using System.Linq;

using AttributesLib.API;
using AttributesLib.Definitions;


namespace AttributesLib.Transfers
{
    internal sealed class AttributeTransferService : IAttributeTransferService
    {
        private readonly IAttributeRegistry _registry;
        private readonly IAttributeTransferHandlerRegistry _handlers;

        public AttributeTransferService(IAttributeRegistry registry, IAttributeTransferHandlerRegistry handlers)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
        }

        public bool Transfer<T>(AttributeDefinition<T> definition, AttributeTransferContext context)
        {
            ArgumentNullException.ThrowIfNull(definition);
            ArgumentNullException.ThrowIfNull(context);
            return Transfer(new AttributeTransferMapping<T>(definition, definition, definition.GetTransferPolicy(context.Kind)), context);
        }

        public bool Transfer<T>(AttributeTransferMapping<T> mapping, AttributeTransferContext context)
        {
            ArgumentNullException.ThrowIfNull(mapping);
            ArgumentNullException.ThrowIfNull(mapping.Input);
            ArgumentNullException.ThrowIfNull(mapping.Output);
            ValidateContext(context);
            ValidateRegistered(mapping.Input);
            ValidateRegistered(mapping.Output);
            if (!Enum.IsDefined(mapping.Policy))
            {
                throw new ArgumentOutOfRangeException(nameof(mapping));
            }

            if ((mapping.Output.Targets & context.Destination.Target) == 0)
            {
                return false;
            }

            if (mapping.Policy == AttributeTransferPolicy.Discard)
            {
                return false;
            }

            List<(T Value, double Weight)> values = [];
            bool hasNonDefaultSource = false;
            foreach (AttributeTransferInput input in context.Inputs)
            {


                if ((mapping.Input.Targets & input.Store.Target) == 0)
                {
                    continue;
                }

                bool hasSourceValue = input.Store.TryGet(mapping.Input, out T value);
                if (hasSourceValue)
                {
                    hasNonDefaultSource = true;
                }

                if (mapping.Policy == AttributeTransferPolicy.Copy && !hasSourceValue)
                {
                    continue;
                }

                values.Add((value, input.Weight));
            }

            if (mapping.Policy != AttributeTransferPolicy.Custom && (!hasNonDefaultSource || values.Count == 0))
            {
                return false;
            }

            T result;
            if (mapping.Policy == AttributeTransferPolicy.Custom)
            {
                result = mapping.Output.CustomTransfer is { } customTransfer
                    ? customTransfer(context)
                    : throw new InvalidOperationException("Custom transfer policies require a callback.");
            }
            else
            {
                IAttributeTransferHandler<T> handler = _handlers.Get<T>() ?? throw new InvalidOperationException($"No transfer handler registered for {typeof(T)}.");
                result = handler.Calculate(values, mapping.Policy);
            }

            if (result is float single && !float.IsFinite(single) || result is double number && !double.IsFinite(number) || !mapping.Output.IsValid(result))
            {
                return false;
            }

            context.Destination.Set(mapping.Output, result);
            return true;
        }

        public void TransferAll(AttributeTransferContext context)
        {
            ValidateContext(context);
            foreach (IAttributeDefinition definition in _registry.Definitions.ToArray())
            {
                if (definition.GetTransferPolicy(context.Kind) == AttributeTransferPolicy.Discard)
                {
                    continue;
                }

                if ((definition.Targets & context.Destination.Target) == 0)
                {
                    continue;
                }

                definition.TransferTo(this, context);
            }
        }
        private void ValidateRegistered<T>(AttributeDefinition<T> definition)
        {
            if (!_registry.TryGet<T>(definition.Code, out AttributeDefinition<T>? registered) || !ReferenceEquals(definition, registered))
            {
                throw new InvalidOperationException($"Attribute '{definition.Code}' is not registered with this definition.");
            }
        }

        private static void ValidateContext(AttributeTransferContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(context.Inputs);
            ArgumentNullException.ThrowIfNull(context.Destination);
            foreach (AttributeTransferInput input in context.Inputs)
            {
                ArgumentNullException.ThrowIfNull(input);
                ArgumentNullException.ThrowIfNull(input.Store);
                if (!double.IsFinite(input.Weight) || input.Weight <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(context), "Input weights must be finite and positive.");
                }
            }
        }

    }
}