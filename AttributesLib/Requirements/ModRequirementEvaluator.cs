using System;

using Vintagestory.API.Common;

namespace AttributesLib.Requirements
{
    public sealed class ModRequirementEvaluator
    {
        private readonly System.Func<string, bool> isEnabled;

        internal ModRequirementEvaluator(ICoreAPI api)
        {
            ArgumentNullException.ThrowIfNull(api);
            isEnabled = api.ModLoader.IsModEnabled;
        }

        public ModRequirementEvaluator(System.Func<string, bool> isEnabled)
        {
            this.isEnabled = isEnabled ?? throw new ArgumentNullException(nameof(isEnabled));
        }

        public bool Matches(ModRequirement requirement)
        {
            ArgumentNullException.ThrowIfNull(requirement);

            foreach (string mod in requirement.AllOf)
            {
                if (!isEnabled(mod))
                {
                    return false;
                }
            }

            foreach (string mod in requirement.NoneOf)
            {
                if (isEnabled(mod))
                {
                    return false;
                }
            }

            if (requirement.AnyOf is not null)
            {
                foreach (string mod in requirement.AnyOf)
                {
                    if (isEnabled(mod))
                    {
                        return true;
                    }
                }

                return false;
            }

            return true;
        }
    }
}


