# AttributesLib: storage fixes, stacking and initial vanilla lifecycle hooks

Copy the AttributesLib and AttributesLib.Tests directories into their respective
projects. The patch is based on your current AttributesLib source.

## Storage regression fixes

WorldAttributeStore was missing OnChanged, so writes did not reach its save
callback. BlockAttributeStore was missing GetDefinitionAttributes, so ordinary
blocks did not inherit JSON defaults. Both methods have been restored.
All five existing WorldBlockStorageTests pass without modifying their tests.

## Stack policies

Choose a stacking policy independently from the transfer policy:

```json
[
  {
    "code": "ingredientQuality",
    "type": "float",
    "defaultValue": 1.0,
    "targets": ["ItemStack"],
    "minimum": 0.0,
    "maximum": 2.0,
    "transferPolicy": "WeightedAverage",
    "stackingPolicy": "WeightedAverage"
  }
]
```

- RequireEqual (default): different resolved values cannot merge.
- WeightedAverage: destination and actually moved quantities determine the
  resulting value. Numeric only. Integer results truncate toward zero.
- Highest / Lowest: retain the greater / lesser value. Numeric only.
- Ignore: leave the destination value as-is, even if the source differs.
- Custom: C# callback only; must be pure, deterministic and return a valid
  merged value. Called for differing values, not identical payloads.

C# example:

```csharp
AttributeDefinition<float> quality = new(
    "examplemod:quality", 1f, AttributeTarget.ItemStack,
    AttributeTransferPolicy.WeightedAverage,
    stackingPolicy: AttributeStackingPolicy.WeightedAverage);
```

A manual merge integration can plan before mutating the inventory:

```csharp
if (attributes.Stacking.TryPlan(destination, source, movedQuantity, out var plan)
    && plan is not null)
{
    // Confirm independently that vanilla/your inventory permits the move.
    // Perform the move and verify exactly movedQuantity items were transferred.
    plan.ApplyTo(destination);
}
```

The plan changes only AttributesLib metadata; it does not move items, bypass
inventory permissions, or alter vanilla attributes such as spoilage. A stale
plan refuses to overwrite newer destination metadata. Different modifiers,
unrecognized saved keys, invalid serialized values and incompatible versions
are treated conservatively: do not relax compatibility if those differ.
Existing equal payloads require no merge calculation.

## Vanilla stacking hooks

- Normal base ItemSlot.CanTakeFrom and ActivateSlotLeftClick compatibility
  queries may temporarily ignore the AttributesLib root ONLY after the merge
  planner validates it, with the normal vanilla check still running.
- Base CollectibleObject.TryMergeStacks validates potential quantities before
  mutation, applies the plan for the actual moved quantity afterwards, and
  leaves a custom merge's unexpected metadata changes alone.
- Both client and server calculate the same deterministic stack policies.
- Dispositions requiring different attribute payloads and moving more than
  256 items in a single operation are deliberately refused by the hook.
  The public planning API is not limited to 256.
- No change to GlobalConstants.IgnoredStackAttributes or normal global equality.
- Vanilla splits use the existing cloned item attributes; no patch is needed.
- Collectibles overriding the merge method are not granted relaxed equality
  automatically. Direct machine output merges and other custom merge paths
  remain conservative; they need a dedicated integration instead of a
  universal equality override.

## Vanilla transfer hooks

- Block.OnBlockPlaced: a held item's registered transfer policies apply to the
  placed block on the server. If a definition supports BlockEntity and the
  target has the storage behavior, that target is preferred; otherwise it can
  use ordinary Block storage. Do not write the same value to both.
- Block.OnBlockRemoved: remove stored position attributes. Player break
  event remains a fallback for a position that is now air.
- Block.GetDrops: only within the actual vanilla SpawnDropsAndRemoveBlock
  call, recover attributes from the block onto drops that match the original
  block ID. Handbook previews and secondary materials are not modified.
  For definitions supporting both targets, prefer an explicitly stored
  source, then BlockEntity over ordinary Block. Orientation variants and
  unrelated drops are not guessed.
- CollectibleObject and Block.OnCreatedByCrafting: transfer attributes to
  the crafting output using recipe ingredient quantities, not the sizes
  of the entire inventory stacks. Exclude tools and non-consumed inputs.
  Only unambiguous one-to-one grid recipes are supported right now.
  Pooled/ambiguous recipes are left unchanged rather than guessing weights.

Hooks are registered once per process with a dedicated Harmony ID, route to
the current API/world, and unpatch when the final API instance disposes. If
patch installation fails, the library logs a warning and leaves the explicit
API available. Transfer errors in the native lifecycle hooks are logged,
rather than canceling vanilla operations. Automatic transfers follow the
registered transfer policies; choose Discard to avoid transfer.

These are first-pass native lifecycle integrations, not a universal patch for
every mod or machine. Custom overrides that bypass the base methods, ground
stack combining, block exchanges/movement, bulk edits that bypass callbacks,
orientation-changing drops, pooled recipes, smelting, cooking, milling,
liquid containers, and custom interaction triggers need targeted integrations.
Ordinary block/world data is still server-only; no live sync has been added.

## Verification

- All 96 NUnit cases passed using the in-process runner.
- Zero compilation errors or warnings in the library/test project build.
- An isolated smoke harness installed the Harmony patches against the actual
  installed game API and tested a 5-of-10 partial inventory merge (20 at 1.0
  plus 5 at 1.3 becomes 25 at 1.06), vanilla placement, removal, and crafting.
- A full running-game multiplayer test and real block-drop lifecycle are
  still required.

Suggested in-game checks:
1. Create stacks with different quality, switch between RequireEqual and
   WeightedAverage, merge partially, fully, and split.
2. Verify temperature/spoilage restrictions and ordinary items are unaffected.
3. Place a quality block, save and reload, break it and recover it. Check
   attributes on the drop, and replace the block with an ordinary one.
4. Craft with unequal ingredient quantities and check the preview and the
   obtained item, including shift crafting.
5. Check that world attributes survive saving and reloading.
