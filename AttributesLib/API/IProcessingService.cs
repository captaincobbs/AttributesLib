using AttributesLib.Processing;

namespace AttributesLib.API
{
    public interface IProcessingService
    {
        /// <summary>Transfers attributes onto a newly created product without changing input quantities.</summary>
        void Apply(ProcessingContext context);
    }
}
