using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Exceptions;

using Newtonsoft.Json.Linq;

namespace AttributesLib.Interactions
{
    internal sealed class AttributeInteractionActionRegistry : IAttributeInteractionActionRegistry
    {
        private readonly Dictionary<string, Func<JObject, AttributeInteractionAction>> factories = new(StringComparer.Ordinal);
        private bool locked;
        private int bindingDepth;
        internal Func<AttributeInteractionContext, Func<AttributeInteractionTransaction, bool>, bool>? ExecuteStaged { get; set; }

        public void Register(string code, Func<JObject, AttributeInteractionAction> factory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            ArgumentNullException.ThrowIfNull(factory);
            if (locked)
            {
                throw new RegistryLockedException("Interaction action registration has closed.");
            }

            if (!factories.TryAdd(code, factory))
            {
                throw new ArgumentException($"Interaction action '{code}' is already registered.");
            }
        }

        internal AttributeInteractionAction Bind(string code, JObject parameters)
        {
            if (!factories.TryGetValue(code, out Func<JObject, AttributeInteractionAction>? factory))
            {
                throw new ArgumentException($"Unknown interaction action '{code}'.");
            }

            if (bindingDepth >= 16)
            {
                throw new ArgumentException("Action nesting exceeds 16.");
            }

            bindingDepth++;
            try
            {
                AttributeInteractionAction action = factory((JObject)parameters.DeepClone()) ?? throw new ArgumentException($"Action '{code}' returned no callbacks.");
                if (action.Prepare is not null)
                {
                    return action.BindExecution(ExecuteStaged ?? throw new InvalidOperationException("No transaction executor configured."));
                }

                return action;
            }
            finally
            {
                bindingDepth--;
            }
        }

        internal void Lock()
        {
            locked = true;
        }
    }
}