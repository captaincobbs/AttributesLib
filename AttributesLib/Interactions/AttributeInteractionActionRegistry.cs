using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Exceptions;

using Newtonsoft.Json.Linq;

namespace AttributesLib.Interactions
{
    internal sealed class AttributeInteractionActionRegistry : IAttributeInteractionActionRegistry
    {
        private readonly Dictionary<string, Func<JObject, AttributeInteractionAction>> _factories = new(StringComparer.Ordinal);
        private bool _locked;
        private int _bindingDepth;
        internal Func<AttributeInteractionContext, Func<AttributeInteractionTransaction, bool>, bool>? ExecuteStaged { get; set; }

        public void Register(string code, Func<JObject, AttributeInteractionAction> factory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            ArgumentNullException.ThrowIfNull(factory);
            if (_locked)
            {
                throw new RegistryLockedException("Interaction action registration has closed.");
            }

            if (!_factories.TryAdd(code, factory))
            {
                throw new ArgumentException($"Interaction action '{code}' is already registered.");
            }
        }

        internal AttributeInteractionAction Bind(string code, JObject parameters)
        {
            if (!_factories.TryGetValue(code, out Func<JObject, AttributeInteractionAction>? factory))
            {
                throw new ArgumentException($"Unknown interaction action '{code}'.");
            }

            if (_bindingDepth >= 16)
            {
                throw new ArgumentException("Action nesting exceeds 16.");
            }

            _bindingDepth++;
            try
            {
                AttributeInteractionAction action = factory((JObject)parameters.DeepClone()) ?? throw new ArgumentException($"Action '{code}' returned no callbacks.");
                return action.Prepare is not null
                    ? action.BindExecution(ExecuteStaged ?? throw new InvalidOperationException("No transaction executor configured."))
                    : action;
            }
            finally
            {
                _bindingDepth--;
            }
        }

        internal void Lock() => _locked = true;
    }
}
