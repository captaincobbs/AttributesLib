using System;
using System.Collections.Generic;
using System.Linq;

using AttributesLib.API;
using AttributesLib.Definitions;
using AttributesLib.Stacking;
using AttributesLib.Storage;
using AttributesLib.Transfers;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace AttributesLib.Processing
{
    internal sealed class WorkpieceService : IWorkpieceService
    {
        internal const string STORAGE_KEY = "attributeslib:workpiece";
        private const int LIMIT = 4096;
        private readonly IAttributeRegistry _registry;
        private readonly IProcessingService _processing;

        internal WorkpieceService(IAttributeRegistry registry, IProcessingService processing)
        {
            this._registry = registry;
            this._processing = processing;
        }

        public bool HasContributions(ItemStack workpiece) => workpiece.Attributes.HasAttribute(STORAGE_KEY);

        public void Record(string process, ItemStack workpiece, ItemStack material, int quantity, bool resumeExisting = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(process);
            ArgumentNullException.ThrowIfNull(workpiece);
            ArgumentNullException.ThrowIfNull(material);
            if (quantity <= 0 || quantity > material.StackSize || ReferenceEquals(workpiece, material))
            {
                throw new ArgumentException("Invalid material contribution.");
            }

            if (!HasContributions(workpiece) && !HasContributions(material) && !_registry.Definitions.Any(definition => (definition.Targets & AttributeTarget.ItemStack) != 0 && definition.GetTransferPolicy(AttributeTransferKind.Processing) != AttributeTransferPolicy.Discard))
            {
                return;
            }

            TreeAttribute? existing = Read(workpiece, process);
            TreeAttribute? incoming = Read(material, process);
            if (resumeExisting && incoming is not null && (quantity != 1 || material.StackSize != 1))
            {
                throw new ArgumentException("Recorded workpieces must be resumed individually.");
            }
            if (resumeExisting && incoming is not null && existing is not null &&
                AttributeStackingService.SamePayload(existing, incoming))
            {
                // Vanilla may have cloned an already-recorded unfinished item during placement.
                return;
            }

            TreeAttribute ledger = existing?.Clone() as TreeAttribute ?? new TreeAttribute();
            ledger.SetInt("version", 1);
            ledger.SetString("process", process);
            TreeAttribute entries = ledger.GetTreeAttribute("materials") as TreeAttribute ?? new TreeAttribute();
            ledger["materials"] = entries;

            if (incoming is not null)
            {
                if (quantity != 1 || material.StackSize != 1)
                {
                    throw new ArgumentException("Recorded workpieces must be resumed individually.");
                }

                foreach (KeyValuePair<string, IAttribute> entry in incoming.GetTreeAttribute("materials"))
                {
                    Append(entries, entry.Value.Clone());
                }
            }
            else
            {
                if (material.Collectible?.Code is not AssetLocation code)
                {
                    throw new ArgumentException("Unresolved material cannot be recorded.");
                }

                TreeAttribute entry = new();
                entry.SetString("code", code.ToString());
                entry.SetInt("class", (int)material.Class);
                entry.SetInt("quantity", quantity);
                if (material.Attributes[AttributeStackingPlan.ROOT_KEY] is IAttribute root)
                {
                    NativeAttributePayload.Validate(root);
                    entry["attributes"] = root.Clone();
                }

                Append(entries, entry);
            }

            NativeAttributePayload.Validate(ledger);
            workpiece.Attributes[STORAGE_KEY] = ledger;
        }

        private static void Append(TreeAttribute entries, IAttribute entry)
        {
            if (entry is not TreeAttribute material || material.GetInt("quantity") <= 0)
            {
                throw new ArgumentException("Invalid recorded material.");
            }

            // Coalesce identical snapshots, preserving exact total quantities.
            foreach (KeyValuePair<string, IAttribute> existing in entries)
            {
                if (existing.Value is TreeAttribute previous && previous.GetString("code") == material.GetString("code") && previous.GetInt("class") == material.GetInt("class") && AttributeStackingService.SamePayload(previous["attributes"], material["attributes"]))
                {
                    previous.SetInt("quantity", checked(previous.GetInt("quantity") + material.GetInt("quantity")));
                    return;
                }
            }

            if (entries.Count >= LIMIT)
            {
                throw new ArgumentException("Too many distinct workpiece contributions.");
            }

            entries[entries.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)] = material;
        }

        private static TreeAttribute? Read(ItemStack stack, string process)
        {
            return !stack.Attributes.HasAttribute(STORAGE_KEY)
                ? null
                : stack.Attributes[STORAGE_KEY] is not TreeAttribute tree || tree.GetInt("version") != 1 || tree.GetString("process") != process || tree.GetTreeAttribute("materials") is not TreeAttribute entries || entries.Count == 0 || entries.Count > LIMIT
                ? throw new ArgumentException("Unknown or incompatible workpiece data.")
                : tree;
        }

        public bool Complete(string process, IWorldAccessor world, ItemStack workpiece, ItemStack product)
        {
            ArgumentNullException.ThrowIfNull(world);
            return Complete(process, workpiece, product, (code, itemClass) => itemClass == EnumItemClass.Item ? world.GetItem(new AssetLocation(code)) : world.GetBlock(new AssetLocation(code)));
        }

        internal bool Complete(string process, ItemStack workpiece, ItemStack product,
            System.Func<string, EnumItemClass, CollectibleObject?> resolve)
        {
            ArgumentNullException.ThrowIfNull(workpiece);
            ArgumentNullException.ThrowIfNull(product);
            ArgumentException.ThrowIfNullOrWhiteSpace(process);
            if (ReferenceEquals(workpiece, product) || workpiece.StackSize <= 0)
            {
                return false;
            }

            TreeAttribute? ledger = Read(workpiece, process);
            List<ProcessingInput> inputs = [];
            if (ledger is not null)
            {
                foreach (KeyValuePair<string, IAttribute> pair in ledger.GetTreeAttribute("materials"))
                {
                    if (pair.Value is not TreeAttribute entry || entry.GetInt("quantity") <= 0 || entry.GetString("code") is not string code || !Enum.IsDefined((EnumItemClass)entry.GetInt("class")))
                    {
                        return false;
                    }

                    CollectibleObject? collectible = resolve(code, (EnumItemClass)entry.GetInt("class"));
                    if (collectible is null || collectible.Code?.ToString() != code)
                    {
                        return false; // Do not silently omit missing materials and change the weights.
                    }

                    ItemStack material = new(collectible, entry.GetInt("quantity"));
                    if (entry["attributes"] is IAttribute root)
                    {
                        NativeAttributePayload.Validate(root);
                        material.Attributes[AttributeStackingPlan.ROOT_KEY] = root.Clone();
                    }

                    inputs.Add(new(material, material.StackSize));
                }
            }

            ItemStack result = product.Clone();
            // Direct attributes on the workpiece provide a fallback. Material contributions,
            // where present, then take precedence for the same attribute.
            if (ledger is null)
            {
                _processing.Apply(new(process, [new(workpiece, 1)], result));
            }
            else
            {
                // Transfer direct attributes only when they are explicitly present.
                if (AttributeStackingService.HasData(workpiece))
                {
                    _processing.Apply(new(process, [new(workpiece, 1)], result));
                }
                _processing.Apply(new(process, inputs, result));
            }

            if (result.Attributes[AttributeStackingPlan.ROOT_KEY] is IAttribute resultRoot)
            {
                product.Attributes[AttributeStackingPlan.ROOT_KEY] = resultRoot.Clone();
            }
            product.Attributes.RemoveAttribute(STORAGE_KEY);
            return true;
        }
    }
}


