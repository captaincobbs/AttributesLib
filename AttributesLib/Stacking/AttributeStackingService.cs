using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Storage;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Stacking
{
    internal sealed class AttributeStackingService : IAttributeStackingService
    {
        private const string RootKey = AttributeStackingPlan.RootKey;
        private const string ValuesKey = "values";
        private readonly IAttributeRegistry registry;
        private readonly IAttributeSerializerRegistry serializers;

        internal AttributeStackingService(IAttributeRegistry registry, IAttributeSerializerRegistry serializers)
        {
            this.registry = registry;
            this.serializers = serializers;
        }

        internal static bool HasData(ItemStack? stack) => stack?.Attributes?.HasAttribute(RootKey) == true;

        public bool TryPlan(ItemStack destination, ItemStack source, int movedQuantity, out AttributeStackingPlan? plan)
        {
            try
            {
                return TryPlanCore(destination, source, movedQuantity, out plan);
            }
            catch (Exception exception) when (exception is not (OutOfMemoryException or StackOverflowException or AccessViolationException))
            {
                // A malformed payload or a failing external validator must not discard item metadata.
                plan = null;
                return false;
            }
        }

        private bool TryPlanCore(ItemStack destination, ItemStack source, int movedQuantity, out AttributeStackingPlan? plan)
        {
            plan = null;
            if (destination is null || source is null || ReferenceEquals(destination, source) || destination.Class != source.Class || destination.Id != source.Id || destination.StackSize <= 0 || movedQuantity <= 0 || movedQuantity > source.StackSize)
            {
                return false;
            }

            IAttribute? destinationRoot = destination.Attributes[RootKey];
            IAttribute? sourceRoot = source.Attributes[RootKey];
            if (SamePayload(destinationRoot, sourceRoot))
            {
                plan = new AttributeStackingPlan(destination, destinationRoot);
                return true;
            }

            if (!SupportedRoot(destinationRoot) || !SupportedRoot(sourceRoot))
            {
                return false;
            }

            // Compare all remaining data, including unknown keys and modifiers. Only known values may differ.
            TreeAttribute destinationRemainder = Remainder(destinationRoot, out TreeAttribute? destinationValues);
            TreeAttribute sourceRemainder = Remainder(sourceRoot, out TreeAttribute? sourceValues);
            ItemStack result = destination.Clone();
            ItemStackAttributeStore destinationStore = new(registry, serializers, destination);
            ItemStackAttributeStore sourceStore = new(registry, serializers, source);
            ItemStackAttributeStore resultStore = new(registry, serializers, result);

            HashSet<string> codes = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, IAttribute> pair in destinationValues)
            {
                codes.Add(pair.Key);
            }
            foreach (KeyValuePair<string, IAttribute> pair in sourceValues)
            {
                codes.Add(pair.Key);
            }

            try
            {
                foreach (string code in codes)
                {
                    if (!registry.TryGet(code, out IAttributeDefinition? definition) || definition is null ||
                        (definition.Targets & AttributeTarget.ItemStack) == 0)
                    {
                        continue;
                    }

                    // Invalid or unrecognized serialized data is deliberately not relaxed.
                    if (!definition.TryMergeStackValue(destinationStore, sourceStore, resultStore, destination.StackSize, movedQuantity))
                    {
                        return false;
                    }

                    destinationValues.RemoveAttribute(code);
                    sourceValues.RemoveAttribute(code);
                }

                CleanRemainder(destinationRemainder, destinationValues);
                CleanRemainder(sourceRemainder, sourceValues);
                if (!SamePayload(destinationRemainder, sourceRemainder))
                {
                    return false;
                }

                plan = new AttributeStackingPlan(destination, result.Attributes[RootKey]);
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or ArithmeticException or KeyNotFoundException)
            {
                return false;
            }
        }

        private static bool SupportedRoot(IAttribute? root)
        {
            return root is null || root is TreeAttribute tree && tree.GetInt("version") == 1 && (!tree.HasAttribute(ValuesKey) || tree[ValuesKey] is TreeAttribute);
        }

        private static TreeAttribute Remainder(IAttribute? root, out TreeAttribute values)
        {
            TreeAttribute tree = root is TreeAttribute original ? (TreeAttribute)original.Clone() : new TreeAttribute();
            values = tree.GetTreeAttribute(ValuesKey) as TreeAttribute ?? new TreeAttribute();
            return tree;
        }

        private static void CleanRemainder(TreeAttribute tree, TreeAttribute values)
        {
            if (values.Count == 0)
            {
                tree.RemoveAttribute(ValuesKey);
            }

            if (tree.Count == 1 && tree.HasAttribute("version"))
            {
                tree.RemoveAttribute("version");
            }
        }

        internal static bool SamePayload(IAttribute? left, IAttribute? right)
        {
            if (left is null || right is null)
            {
                return left is null && right is null;
            }

            if (ReferenceEquals(left, right))
            {
                return true;
            }

            try
            {
                TreeAttribute first = new();
                TreeAttribute second = new();
                first["value"] = left;
                second["value"] = right;
                return AttributeTreePersistence.Encode(first).AsSpan().SequenceEqual(AttributeTreePersistence.Encode(second));
            }
            catch (Exception exception) when (exception is not (OutOfMemoryException or StackOverflowException or AccessViolationException))
            {
                return false;
            }
        }
    }
}