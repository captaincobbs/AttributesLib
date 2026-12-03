using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Stacking;
using AttributesLib.Transfers;

using Vintagestory.API.Common;

namespace AttributesLib.Processing
{
    internal sealed class ProcessingService : IProcessingService
    {
        private readonly IAttributeTransferService transfers;
        private readonly System.Func<ItemStack, IAttributeStore> getStore;

        internal ProcessingService(IAttributeTransferService transfers, System.Func<ItemStack, IAttributeStore> getStore)
        {
            this.transfers = transfers;
            this.getStore = getStore;
        }

        public void Apply(ProcessingContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentException.ThrowIfNullOrWhiteSpace(context.Code);
            ArgumentNullException.ThrowIfNull(context.Inputs);
            ArgumentNullException.ThrowIfNull(context.Output);
            List<AttributeTransferInput> inputs = [];
            foreach (ProcessingInput input in context.Inputs)
            {
                ArgumentNullException.ThrowIfNull(input);
                ArgumentNullException.ThrowIfNull(input.Stack);
                if (input.Quantity <= 0 || input.Quantity > input.Stack.StackSize ||
                    ReferenceEquals(input.Stack, context.Output))
                {
                    throw new ArgumentException("Invalid processing input quantity or output aliases an input.");
                }

                inputs.Add(new(getStore(input.Stack), input.Quantity));
            }

            if (inputs.Count == 0)
            {
                return;
            }

            ItemStack product = context.Output.Clone();
            transfers.TransferAll(new(inputs, getStore(product), AttributeTransferKind.Processing)
            {
                ProcessingCode = context.Code
            });
            if (product.Attributes[AttributeStackingPlan.ROOT_KEY] is { } root)
            {
                context.Output.Attributes[AttributeStackingPlan.ROOT_KEY] = root.Clone();
            }
        }
    }
}