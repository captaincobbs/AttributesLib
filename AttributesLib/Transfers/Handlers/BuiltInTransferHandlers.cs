using AttributesLib.API;

namespace AttributesLib.Transfers.Handlers
{
    internal static class BuiltInTransferHandlers
    {
        public static void Register(IAttributeTransferHandlerRegistry registry)
        {
            registry.Register(new NumericTransferHandler<int>());
            registry.Register(new NumericTransferHandler<long>());
            registry.Register(new NumericTransferHandler<float>());
            registry.Register(new NumericTransferHandler<double>());

            registry.Register(new CopyTransferHandler<bool>());
            registry.Register(new CopyTransferHandler<string>());
        }
    }
}
