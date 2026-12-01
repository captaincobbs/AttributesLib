using System;

using AttributesLib.Requirements;

namespace AttributesLib.Interactions
{
    public sealed class AttributeInteractionDefinition
    {
        public string Code { get; }
        public string Trigger { get; }
        public int Priority { get; }
        public AttributeRequirementGroup Requirements { get; }
        public Func<AttributeInteractionContext, bool> IsApplicable { get; }
        public Func<AttributeInteractionContext, bool> Execute { get; }

        /// <param name="isApplicable">Side-effect-free check of target and material applicability.</param>
        /// <param name="execute">Revalidate and perform the action. Return false only if no changes were made.</param>
        public AttributeInteractionDefinition(string code, string trigger, Func<AttributeInteractionContext, bool> execute, AttributeRequirementGroup? requirements = null, Func<AttributeInteractionContext, bool>? isApplicable = null, int priority = 0)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            ArgumentException.ThrowIfNullOrWhiteSpace(trigger);
            Code = code;
            Trigger = trigger;
            Priority = priority;
            Execute = execute ?? throw new ArgumentNullException(nameof(execute));
            Requirements = requirements ?? new AttributeRequirementGroup();
            IsApplicable = isApplicable ?? (_ => true);
        }
    }
}
