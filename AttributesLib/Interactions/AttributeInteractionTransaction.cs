using System;
using System.Collections.Generic;

using AttributesLib.API;

using Vintagestory.API.Common;

namespace AttributesLib.Interactions
{
    /// <summary>Stages changes on detached item stacks. Do not mutate live objects during preparation.</summary>
    public sealed class AttributeInteractionTransaction
    {
        private sealed class Entry(ItemSlot slot)
        {
            public ItemSlot Slot { get; } = slot;
            public ItemStack? Original { get; } = slot.Itemstack;
            public ItemStack? Working { get; set; } = slot.Itemstack?.Clone();
            public bool Changed { get; set; }
        }

        private readonly Dictionary<ItemSlot, Entry> _entries = new(ReferenceEqualityComparer.Instance);
        private readonly IAttributeRegistry _registry;
        private readonly System.Func<ItemStack, IAttributeStore> _createStore;
        private readonly Random _random;
        private bool _committed;
        private readonly List<Action> _notifications = [];

        public AttributeInteractionContext Context { get; }

        internal AttributeInteractionTransaction(AttributeInteractionContext context, IAttributeRegistry registry,
            System.Func<ItemStack, IAttributeStore> createStore, Random random)
        {
            Context = context;
            this._registry = registry;
            this._createStore = createStore;
            this._random = random;
        }

        private Entry EntryFor(string target)
        {
            if (_committed)
            {
                throw new InvalidOperationException("Transaction has already completed.");
            }

            ItemSlot? slot = target switch
            {
                "heldItem" => Context.HeldItem,
                "targetItem" => Context.TargetItem,
                _ => null
            } ?? throw new InvalidOperationException($"'{target}' is not a live item slot.");
            if (!_entries.TryGetValue(slot, out Entry? entry))
            {
                entry = new Entry(slot);
                _entries.Add(slot, entry);
            }

            return entry;
        }

        public ItemStack? GetItem(string target) => EntryFor(target).Working?.Clone();

        public void SetItem(string target, ItemStack? stack)
        {
            Entry entry = EntryFor(target);
            if (stack is not null && (stack.StackSize <= 0 || stack.StackSize > stack.Collectible.MaxStackSize || stack.StackSize > entry.Slot.MaxSlotStackSize))
            {
                throw new ArgumentException("Invalid stack quantity.");
            }

            entry.Working = stack?.Clone();
            entry.Changed = true;
        }

        public IAttributeStore EditItemAttributes(string target)
        {
            Entry entry = EntryFor(target);
            if (entry.Working is null)
            {
                throw new InvalidOperationException("Cannot modify an empty item slot.");
            }

            entry.Changed = true;
            return _createStore(entry.Working);
        }

        public decimal Evaluate(AttributeExpression expression)
        {
            ArgumentNullException.ThrowIfNull(expression, nameof(expression));
            return expression.Evaluate((target, code, character, baseValue) =>
            {
                if (!character && target is "heldItem" or "targetItem")
                {
                    ItemStack stack = EntryFor(target).Working ?? throw new InvalidOperationException("Missing item.");
                    IAttributeStore store = _createStore(stack);
                    return !_registry.TryGet(code, out IAttributeDefinition? definition) || definition is null || (definition.Targets & store.Target) == 0
                        ? throw new ArgumentException($"Unknown or incompatible attribute '{code}'.")
                        : AttributeExpression.Number(definition.ReadRequirementValue(store, baseValue));
                }

                return AttributeExpression.Read(Context.Requirements, _registry, target, code, character, baseValue);
            }, _random);
        }

        internal IAttributeStore ReadStore(string target)
        {
            return target is "heldItem" or "targetItem"
                ? _createStore(EntryFor(target).Working ?? throw new InvalidOperationException("Missing item."))
                : Context.Requirements.TryGetStore(target, out IAttributeStore? store) && store is not null
                ? store
                : throw new InvalidOperationException($"Missing store '{target}'.");
        }

        internal void AfterCommit(Action notification)
        {
            if (_committed)
            {
                throw new InvalidOperationException("Transaction has already completed.");
            }

            _notifications.Add(notification);
        }

        internal bool Commit()
        {
            if (_committed)
            {
                throw new InvalidOperationException("Transaction has already completed.");
            }

            _committed = true;
            // Check every slot before changing any slot. Only item stacks participate in this transaction.
            foreach (Entry entry in _entries.Values)
            {
                if (!ReferenceEquals(entry.Slot.Itemstack, entry.Original))
                {
                    return false;
                }

                if (!entry.Changed)
                {
                    continue;
                }

                if (entry.Slot.Inventory is { } inventory && (inventory.TakeLocked || inventory.PutLocked) ||
                    entry.Original is not null && !entry.Slot.CanTake())
                {
                    return false;
                }

                if (entry.Working is { } stack && (entry.Original is null ||
                    !ReferenceEquals(entry.Original.Collectible, stack.Collectible) || stack.StackSize > entry.Original.StackSize) &&
                    !entry.Slot.CanHold(new DummySlot(stack)))
                {
                    return false;
                }
            }

            // Clone once more before publishing so retained preparation stores cannot edit live data.
            foreach (Entry entry in _entries.Values)
            {
                if (entry.Changed)
                {
                    entry.Working = entry.Working?.Clone();
                }
            }

            // Publish all stacks before notifying observers. No callbacks run during preparation.
            foreach (Entry entry in _entries.Values)
            {
                if (entry.Changed)
                {
                    entry.Slot.Itemstack = entry.Working;
                }
            }

            foreach (Entry entry in _entries.Values)
            {
                if (entry.Changed)
                {
                    entry.Slot.MarkDirty();
                }
            }

            foreach (Action notification in _notifications)
            {
                notification();
            }

            return true;
        }
    }
}