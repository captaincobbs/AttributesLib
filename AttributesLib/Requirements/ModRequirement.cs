using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AttributesLib.Requirements
{
    public sealed class ModRequirement
    {
        public string[] AllOf { get; init; } = [];
        public string[]? AnyOf { get; init; }
        public string[] NoneOf { get; init; } = [];

        internal JToken? JsonCondition { get; private set; }

        internal static ModRequirement FromJson(JToken condition)
        {
            ModRequirement requirements = new();
            if (condition is JObject groups)
            {
                try
                {
                    requirements = groups.ToObject<ModRequirement>() ?? requirements;
                }
                catch (JsonException)
                {
                    // The legacy properties cannot represent version selectors. Keep the original condition.
                }
            }

            requirements.JsonCondition = condition.DeepClone();
            return requirements;
        }
    }
}

