using System.Numerics;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Modifiers;

namespace AttributesLib.Extensions
{
    public static class AttributeStoreExtensions
    {
        public static T GetEffective<T>(this IAttributeStore store, AttributeDefinition<T> definition) where T : INumber<T>
        {
            T baseValue = store.Get(definition);
            if (store is not IAttributeModifierStore modifierStore)
            {
                return baseValue;
            }

            T result = AttributeCalculator.CalculateNumeric(baseValue, modifierStore.GetModifiers(definition));
            if (!T.IsFinite(result) || !definition.IsValid(result))
            {
                return baseValue;
            }

            return result;
        }
        public static bool GetEffectiveBoolean(this IAttributeStore store, AttributeDefinition<bool> definition)
        {
            bool baseValue = store.Get(definition);
            if (store is not IAttributeModifierStore modifiers)
            {
                return baseValue;
            }

            bool result = AttributeCalculator.CalculatorBoolean(baseValue, modifiers.GetModifiers(definition));
            return definition.IsValid(result) ? result : baseValue;
        }

        public static T GetEffectiveReplacement<T>(this IAttributeStore store, AttributeDefinition<T> definition)
        {
            T baseValue = store.Get(definition);
            if (store is not IAttributeModifierStore modifiers)
            {
                return baseValue;
            }

            T result = AttributeCalculator.CalculateReplacement(baseValue, modifiers.GetModifiers(definition));
            return definition.IsValid(result) ? result : baseValue;
        }

    }
}