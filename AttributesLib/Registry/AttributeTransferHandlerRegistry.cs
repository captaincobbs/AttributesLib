using System;
using System.Collections.Generic;

using AttributesLib.API;

namespace AttributesLib.Registry
{
    internal sealed class AttributeTransferHandlerRegistry : IAttributeTransferHandlerRegistry
    {
        private readonly Dictionary<Type, IAttributeTransferHandler> _handlers = [];

        public bool Contains(Type type) => _handlers.ContainsKey(type);

        public IAttributeTransferHandler<T>? Get<T>() => _handlers.TryGetValue(typeof(T), out IAttributeTransferHandler? handler) ? (IAttributeTransferHandler<T>)handler : null;

        public void Register<T>(IAttributeTransferHandler<T> handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            if (handler.ValueType != typeof(T))
            {
                throw new ArgumentException("Handler value type does not match its registration.", nameof(handler));
            }

            if (!_handlers.TryAdd(typeof(T), handler))
            {
                throw new InvalidOperationException($"A transfer handler for {typeof(T)} is already registered.");
            }
        }

        public bool TryGet<T>(out IAttributeTransferHandler<T>? handler)
        {
            bool result = _handlers.TryGetValue(typeof(T), out IAttributeTransferHandler? baseHandler);
            handler = result ? baseHandler as IAttributeTransferHandler<T> : null;
            return result;
        }
    }
}

