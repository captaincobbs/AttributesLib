using Vintagestory.API.Datastructures;

namespace AttributesLib.PlayerStats
{
    internal static class PlayerEffectPersistence
    {
        internal static float ResolveCapacity(
            ITreeAttribute attributes, string key, float current, float legacyBaseline, float addition, float multiplier)
        {
            bool active = addition != 0f || multiplier != 1f;
            ITreeAttribute? record = attributes.GetTreeAttribute(key);
            float baseline = current;
            if (record is not null && record.GetFloat("applied") == current &&
                float.IsFinite(record.GetFloat("base", float.NaN)))
            {
                baseline = record.GetFloat("base");
            }
            else if (record is null && active && current == Scale(legacyBaseline, addition, multiplier))
            {
                // Older CobbsClasses versions could save the adjusted capacity directly.
                baseline = legacyBaseline;
            }

            if (!active)
            {
                if (record is not null)
                {
                    attributes.RemoveAttribute(key);
                }

                return baseline;
            }

            float adjusted = Scale(baseline, addition, multiplier);
            if (record?.GetFloat("base") != baseline || record.GetFloat("applied") != adjusted)
            {
                record = attributes.GetOrAddTreeAttribute(key);
                record.SetFloat("base", baseline);
                record.SetFloat("applied", adjusted);
            }

            return adjusted;
        }

        private static float Scale(float baseline, float addition, float multiplier)
        {
            return (float)System.Math.Clamp((double)baseline * multiplier + addition, 0d, float.MaxValue);
        }

        public static void WriteVersionedFloat(ITreeAttribute tree, string key, float value, float fallback, float minimum, float maximum)
        {
            tree.SetFloat(key, PlayerStatMath.ClampFinite(value, minimum, maximum, fallback));
            tree.SetInt(key + ":version", 1);
        }

        public static float ReadVersionedFloat(ITreeAttribute tree, string key, float fallback, float minimum, float maximum)
        {
            if (tree.GetInt(key + ":version", 0) is not (0 or 1))
            {
                return fallback;
            }

            return PlayerStatMath.ClampFinite(tree.GetFloat(key, fallback), minimum, maximum, fallback);
        }
    }
}
