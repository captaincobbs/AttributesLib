using System;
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
            ArgumentNullException.ThrowIfNull(store, nameof(store));
            ArgumentNullException.ThrowIfNull(definition, nameof(definition));

            T baseValue = store.Get(definition);
            if (store is not IAttributeModifierStore modifierStore)
            {
                return baseValue;
            }

            T result = AttributeCalculator.CalculateNumeric(baseValue, modifierStore.GetModifiers(definition));
            return !T.IsFinite(result) || !definition.IsValid(result) ? baseValue : result;
        }
        public static bool GetEffectiveBoolean(this IAttributeStore store, AttributeDefinition<bool> definition)
        {
            ArgumentNullException.ThrowIfNull(store, nameof(store));
            ArgumentNullException.ThrowIfNull(definition, nameof(definition));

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
            ArgumentNullException.ThrowIfNull(store, nameof(store));
            ArgumentNullException.ThrowIfNull(definition, nameof(definition));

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