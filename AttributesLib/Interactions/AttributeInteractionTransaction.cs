using System;
using System.Collections.Generic;

using AttributesLib.API;
using AttributesLib.Definitions;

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

        private readonly Dictionary<ItemSlot, Entry> entries = new(ReferenceEqualityComparer.Instance);
        private readonly IAttributeRegistry registry;
        private readonly System.Func<ItemStack, IAttributeStore> createStore;
        private readonly Random random;
        private bool committed;
        private readonly List<Action> notifications = [];

        public AttributeInteractionContext Context { get; }

        internal AttributeInteractionTransaction(AttributeInteractionContext context, IAttributeRegistry registry,
            System.Func<ItemStack, IAttributeStore> createStore, Random random)
        {
            Context = context;
            this.registry = registry;
            this.createStore = createStore;
            this.random = random;
        }

        private Entry EntryFor(string target)
        {
            if (committed)
            {
                throw new InvalidOperationException("Transaction has already completed.");
            }

            ItemSlot? slot = target switch
            {
                "heldItem" => Context.HeldItem,
                "targetItem" => Context.TargetItem,
                _ => null
            } ?? throw new InvalidOperationException($"'{target}' is not a live item slot.");
            if (!entries.TryGetValue(slot, out Entry? entry))
            {
                entry = new Entry(slot);
                entries.Add(slot, entry);
            }

            return entry;
        }

        public ItemStack? GetItem(string target)
        {
            return EntryFor(target).Working?.Clone();
        }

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
            return createStore(entry.Working);
        }

        public decimal Evaluate(AttributeExpression expression)
        {
            return expression.Evaluate((target, code, character, baseValue) =>
            {
                if (!character && target is "heldItem" or "targetItem")
                {
                    ItemStack stack = EntryFor(target).Working ?? throw new InvalidOperationException("Missing item.");
                    IAttributeStore store = createStore(stack);
                    if (!registry.TryGet(code, out IAttributeDefinition? definition) || definition is null || (definition.Targets & store.Target) == 0)
                    {
                        throw new ArgumentException($"Unknown or incompatible attribute '{code}'.");
                    }

                    return AttributeExpression.Number(definition.ReadRequirementValue(store, baseValue));
                }

                return AttributeExpression.Read(Context.Requirements, registry, target, code, character, baseValue);
            }, random);
        }

        internal IAttributeStore ReadStore(string target)
        {
            if (target is "heldItem" or "targetItem")
            {
                return createStore(EntryFor(target).Working ?? throw new InvalidOperationException("Missing item."));
            }

            if (Context.Requirements.TryGetStore(target, out IAttributeStore? store) && store is not null)
            {
                return store;
            }

            throw new InvalidOperationException($"Missing store '{target}'.");
        }

        internal void AfterCommit(Action notification)
        {
            if (committed)
            {
                throw new InvalidOperationException("Transaction has already completed.");
            }

            notifications.Add(notification);
        }

        internal bool Commit()
        {
            if (committed)
            {
                throw new InvalidOperationException("Transaction has already completed.");
            }

            committed = true;
            // Check every slot before changing any slot. Only item stacks participate in this transaction.
            foreach (Entry entry in entries.Values)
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
            foreach (Entry entry in entries.Values)
            {
                if (entry.Changed)
                {
                    entry.Working = entry.Working?.Clone();
                }
            }

            // Publish all stacks before notifying observers. No callbacks run during preparation.
            foreach (Entry entry in entries.Values)
            {
                if (entry.Changed)
                {
                    entry.Slot.Itemstack = entry.Working;
                }
            }

            foreach (Entry entry in entries.Values)
            {
                if (entry.Changed)
                {
                    entry.Slot.MarkDirty();
                }
            }

            foreach (Action notification in notifications)
            {
                notification();
            }

            return true;
        }
    }
}