using System;

using AttributesLib.Interactions;

using Newtonsoft.Json.Linq;

namespace AttributesLib.API
{
    public interface IAttributeInteractionActionRegistry
    {
        /// <summary>Register a factory that validates JSON parameters and binds callbacks. The factory must not mutate game state.</summary>
        void Register(string code, Func<JObject, AttributeInteractionAction> factory);
    }
}
