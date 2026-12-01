using System;

namespace AttributesLib.Interactions
{
    public sealed class AttributeInteractionAction
    {
        public Func<AttributeInteractionContext, bool> Execute { get; }
        public Func<AttributeInteractionContext, bool>? IsApplicable { get; }
        public Func<AttributeInteractionTransaction, bool>? Prepare { get; }

        public AttributeInteractionAction(Func<AttributeInteractionContext, bool> execute, Func<AttributeInteractionContext, bool>? isApplicable = null) : this(execute, isApplicable, null)
        {
        }

        private AttributeInteractionAction(Func<AttributeInteractionContext, bool> execute, Func<AttributeInteractionContext, bool>? isApplicable, Func<AttributeInteractionTransaction, bool>? prepare)
        {
            Execute = execute ?? throw new ArgumentNullException(nameof(execute));
            IsApplicable = isApplicable;
            Prepare = prepare;
        }

        /// <summary>Register a preparation callback that edits only detached transaction items.</summary>
        public static AttributeInteractionAction Staged(Func<AttributeInteractionTransaction, bool> prepare)
        {
            ArgumentNullException.ThrowIfNull(prepare);
            return new AttributeInteractionAction(_ => throw new InvalidOperationException("Staged action must be bound through the action registry."), null, prepare);
        }

        internal AttributeInteractionAction BindExecution(Func<AttributeInteractionContext, Func<AttributeInteractionTransaction, bool>, bool> execute)
        {
            return Prepare is { } prepare ? new AttributeInteractionAction(context => execute(context, prepare), null, prepare) : this;
        }
    }
}
