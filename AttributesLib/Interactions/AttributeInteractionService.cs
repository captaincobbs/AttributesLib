using System;

using AttributesLib.API;
using AttributesLib.Requirements;

using Vintagestory.API.Common;

namespace AttributesLib.Interactions
{
    internal sealed class AttributeInteractionService : IAttributeInteractionService
    {
        private readonly IAttributeInteractionRegistry registry;
        private readonly AttributeRequirementEvaluator requirements;
        private readonly EnumAppSide side;

        internal AttributeInteractionService(IAttributeInteractionRegistry registry,
            AttributeRequirementEvaluator requirements, EnumAppSide side)
        {
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
            this.requirements = requirements ?? throw new ArgumentNullException(nameof(requirements));
            this.side = side;
        }

        public AttributeInteractionResult Check(string code, AttributeInteractionContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return registry.TryGet(code, out AttributeInteractionDefinition? definition) && definition is not null ? CheckDefinition(definition, context) : AttributeInteractionResult.NotFound;
        }

        public AttributeInteractionResult TryExecute(string code, AttributeInteractionContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            if (!IsAuthoritative(context))
            {
                return AttributeInteractionResult.NotAuthoritative;
            }

            return registry.TryGet(code, out AttributeInteractionDefinition? definition) && definition is not null ? ExecuteDefinition(definition, context) : AttributeInteractionResult.NotFound;
        }

        public AttributeInteractionResult TryExecuteFirst(string trigger, AttributeInteractionContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            if (!IsAuthoritative(context))
            {
                return AttributeInteractionResult.NotAuthoritative;
            }

            AttributeInteractionResult outcome = AttributeInteractionResult.NotFound;
            foreach (AttributeInteractionDefinition definition in registry.GetForTrigger(trigger))
            {
                AttributeInteractionResult result = ExecuteDefinition(definition, context);
                if (result == AttributeInteractionResult.Executed)
                {
                    return result;
                }

                // Keep a useful denial result if no later interaction succeeds.
                if (outcome == AttributeInteractionResult.NotFound || outcome == AttributeInteractionResult.NotApplicable || result == AttributeInteractionResult.RequirementsNotMet)
                {
                    outcome = result;
                }
            }

            return outcome;
        }

        private bool IsAuthoritative(AttributeInteractionContext context)
        {
            return side == EnumAppSide.Server && (context.Actor is null || context.Actor.World?.Side == EnumAppSide.Server);
        }

        private AttributeInteractionResult CheckDefinition(AttributeInteractionDefinition definition, AttributeInteractionContext context)
        {
            if (!definition.IsApplicable(context))
            {
                return AttributeInteractionResult.NotApplicable;
            }

            return requirements.Matches(definition.Requirements, context.Requirements) ? AttributeInteractionResult.Ready : AttributeInteractionResult.RequirementsNotMet;
        }

        private AttributeInteractionResult ExecuteDefinition(AttributeInteractionDefinition definition, AttributeInteractionContext context)
        {
            AttributeInteractionResult result = CheckDefinition(definition, context);
            if (result != AttributeInteractionResult.Ready)
            {
                return result;
            }

            // Do not swallow callback exceptions or try another action after a partial mutation.
            return definition.Execute(context) ? AttributeInteractionResult.Executed : AttributeInteractionResult.Declined;
        }
    }
}

