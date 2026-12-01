using Vintagestory.API.Common;

namespace AttributesLib.API
{
    public interface IWorkpieceService
    {
        /// <summary>Record consumed material on a native, persistable unfinished item.</summary>
        void Record(string process, ItemStack workpiece, ItemStack material, int quantity, bool resumeExisting = false);
        /// <summary>Apply recorded contributions to a newly produced stack, without consuming anything.</summary>
        bool Complete(string process, IWorldAccessor world, ItemStack workpiece, ItemStack product);
        bool HasContributions(ItemStack workpiece);
    }
}