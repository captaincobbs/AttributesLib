using System;

using Newtonsoft.Json.Linq;

using RequirementLib;

using Vintagestory.API.Common;

namespace AttributesLib.Requirements
{
    public sealed class ModRequirementEvaluator
    {
        private readonly ModRequirements _requirements;

        internal ModRequirementEvaluator(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            _requirements = new ModRequirements(api.ModLoader);
        }

        public ModRequirementEvaluator(System.Func<string, bool> isEnabled)
        {
            _requirements = new ModRequirements(isEnabled);
        }

        public bool Matches(ModRequirement requirement)
        {
            ArgumentNullException.ThrowIfNull(requirement);
            if (requirement.JsonCondition is { } condition)
            {
                return _requirements.Matches(condition);
            }

            JObject groups = new()
            {
                ["allOf"] = new JArray(requirement.AllOf),
                ["noneOf"] = new JArray(requirement.NoneOf)
            };
            if (requirement.AnyOf is { } anyOf)
            {
                groups["anyOf"] = new JArray(anyOf);
            }

            return _requirements.Matches(groups);
        }

        internal bool MatchesCondition(JToken? condition) => _requirements.Matches(condition);
    }
}
