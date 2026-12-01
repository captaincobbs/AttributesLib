using System;

namespace AttributesLib.API
{
    public interface IAttributeTransferHandlerRegistry
    {
        void Register<T>(IAttributeTransferHandler<T> handler);
        IAttributeTransferHandler<T>? Get<T>();
        bool TryGet<T>(out IAttributeTransferHandler<T>? handler);
        bool Contains(Type type);
    }
}