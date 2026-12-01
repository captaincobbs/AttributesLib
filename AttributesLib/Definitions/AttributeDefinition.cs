using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

using AttributesLib.API;
using AttributesLib.Extensions;
using AttributesLib.Diagnostics;
using Newtonsoft.Json.Linq;
using AttributesLib.Stacking;
using AttributesLib.Transfers;

namespace AttributesLib.Definitions
{
    public sealed class AttributeDefinition<T> : IAttributeDefinition, IAttributeDiagnostics
    {
        public string Code { get; }
        public Type ValueType => typeof(T);
        public T DefaultValue { get; }
        object? IAttributeDefinition.DefaultValue => DefaultValue;
        public AttributeTarget Targets { get; }
        public AttributeTransferPolicy TransferPolicy { get; }
        public IReadOnlyDictionary<AttributeTransferKind, AttributeTransferPolicy> TransferPolicies { get; }
        public AttributeTransferPolicy GetTransferPolicy(AttributeTransferKind kind)
        {
            return TransferPolicies.TryGetValue(kind, out AttributeTransferPolicy policy) ? policy : TransferPolicy;
        }
        public AttributeStackingPolicy StackingPolicy { get; }
        public Func<AttributeStackingContext<T>, T>? CustomStacking { get; }
        public Func<T, bool>? Validator { get; }
        public Func<AttributeTransferContext, T>? CustomTransfer { get; }

        public bool IsValid(object? value)
        {
            return value is T typed && (Validator?.Invoke(typed) ?? true);
        }

        bool IAttributeDiagnostics.TryGetStoredValue(IAttributeStore store, out object? value)
        {
            bool found = store.TryGetStored(this, out T stored);
            value = stored;
            return found;
        }

        IEnumerable<string> IAttributeDiagnostics.DescribeModifiers(IAttributeModifierStore store)
        {
            return DiagnosticValue.DescribeModifiers(this, store);
        }

        void IAttributeDiagnostics.SetFromJson(IAttributeStore store, JToken token)
        {
            store.Set(this, DiagnosticValue.Parse<T>(token));
        }

        bool IAttributeDefinition.HasValue(IAttributeStore store) => store.TryGet(this, out _);

        object? IAttributeDefinition.ReadRequirementValue(IAttributeStore store, bool useBaseValue)
        {
            if (useBaseValue)
            {
                return store.Get(this);
            }

            return (object)this switch
            {
                AttributeDefinition<int> definition => store.GetEffective(definition),
                AttributeDefinition<long> definition => store.GetEffective(definition),
                AttributeDefinition<float> definition => store.GetEffective(definition),
                AttributeDefinition<double> definition => store.GetEffective(definition),
                AttributeDefinition<decimal> definition => store.GetEffective(definition),
                AttributeDefinition<bool> definition => store.GetEffectiveBoolean(definition),
                _ => store.GetEffectiveReplacement(this)
            };
        }

        bool IAttributeDefinition.TransferTo(IAttributeTransferService transfers, AttributeTransferContext context)
        {
            return transfers.Transfer(this, context);
        }

        bool IAttributeDefinition.TryMergeStackValue(IAttributeStore destination, IAttributeStore source, IAttributeStore result, int destinationQuantity, int movedQuantity)
        {
            return AttributeStackingCalculator.TryMerge(this, destination, source, result, destinationQuantity, movedQuantity);
        }

        public AttributeDefinition(string code, T defaultValue, AttributeTarget targets, AttributeTransferPolicy transferPolicy, Func<T, bool>? validator, Func<AttributeTransferContext, T>? customTransfer)
            : this(code, defaultValue, targets, transferPolicy, validator, customTransfer, AttributeStackingPolicy.RequireEqual)
        {
        }

        public AttributeDefinition(string code, T defaultValue, AttributeTarget targets, AttributeTransferPolicy transferPolicy,
            Func<T, bool>? validator, Func<AttributeTransferContext, T>? customTransfer,
            AttributeStackingPolicy stackingPolicy, Func<AttributeStackingContext<T>, T>? customStacking)
            : this(code, defaultValue, targets, transferPolicy, validator, customTransfer, stackingPolicy, customStacking, null)
        {
        }

        public AttributeDefinition(string code, T defaultValue, AttributeTarget targets, AttributeTransferPolicy transferPolicy, Func<T, bool>? validator = null, Func<AttributeTransferContext, T>? customTransfer = null, AttributeStackingPolicy stackingPolicy = AttributeStackingPolicy.RequireEqual, Func<AttributeStackingContext<T>, T>? customStacking = null, IReadOnlyDictionary<AttributeTransferKind, AttributeTransferPolicy>? transferPolicies = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);

            if (targets == AttributeTarget.None || (targets & ~AttributeTarget.All) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(targets));
            }

            if (!Enum.IsDefined(transferPolicy))
            {
                throw new ArgumentOutOfRangeException(nameof(transferPolicy));
            }

            if (!Enum.IsDefined(stackingPolicy) || (stackingPolicy == AttributeStackingPolicy.Custom && customStacking is null))
            {
                throw new ArgumentException("Invalid stacking policy or missing custom callback.", nameof(stackingPolicy));
            }

            if (stackingPolicy is AttributeStackingPolicy.WeightedAverage or AttributeStackingPolicy.Highest or AttributeStackingPolicy.Lowest &&
                typeof(T) != typeof(int) && typeof(T) != typeof(long) && typeof(T) != typeof(float) && typeof(T) != typeof(double))
            {
                throw new ArgumentException("Numeric stacking policies require a supported numeric type.", nameof(stackingPolicy));
            }

            StackingPolicy = stackingPolicy;
            CustomStacking = customStacking;
            Code = code;
            DefaultValue = defaultValue;
            Targets = targets;
            TransferPolicy = transferPolicy;
            Dictionary<AttributeTransferKind, AttributeTransferPolicy> policies = [];
            if (transferPolicies is not null)
            {
                foreach (KeyValuePair<AttributeTransferKind, AttributeTransferPolicy> entry in transferPolicies)
                {
                    if (!Enum.IsDefined(entry.Key) || !Enum.IsDefined(entry.Value) || entry.Value == AttributeTransferPolicy.Custom && customTransfer is null)
                    {
                        throw new ArgumentException("Invalid operation-specific transfer policy.", nameof(transferPolicies));
                    }

                    policies.Add(entry.Key, entry.Value);
                }
            }

            TransferPolicies = new ReadOnlyDictionary<AttributeTransferKind, AttributeTransferPolicy>(policies);
            Validator = validator;

            if (transferPolicy == AttributeTransferPolicy.Custom && customTransfer is null)
            {
                throw new ArgumentException("Custom transfer policies require a callback.", nameof(customTransfer));
            }

            CustomTransfer = customTransfer;

            if (!IsValid(defaultValue))
            {
                throw new ArgumentException("The default value must satisfy attribute validation.", nameof(defaultValue));
            }
        }
    }
}