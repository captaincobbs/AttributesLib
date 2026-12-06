# AttributesLib

AttributesLib 0.4.2 requires RequirementLib 0.4.0 or later. JSON definitions, displays, and interactions use RequirementLib for their mod checks. Existing C# calls to AttributesLib's `ModRequirementEvaluator` still work. A mod check inside an interaction's `requirements` is evaluated when the action is tried.


AttributesLib is a Vintage Story library for adding player bonuses, storing values on items and blocks, class-specific json interactions, and managing class + trait mod compatibility. See [TRAITS.md](TRAITS.md) for the attributes traits can grant, their ranges, and any mods they require. The purpose of this mod is to make creating class mods as easy as possible.

## Building

1. Run cake.build
2. 

## Install

1. Use Vintage Story 1.22.7 with the current release of AttributesLib.
2. Put the AttributesLib ZIP in your Vintage Story `Mods` folder. On Windows, the default is `%APPDATA%\VintagestoryData\Mods`. Leave the ZIP packed.
3. Enable AttributesLib in the mod manager. For multiplayer, install the same version on the server and on each client.

## Commands

An admin can run these commands in game. The first temporarily sets mining speed to 125% of normal. The second removes that override.

```text
/attributes playerstat miningSpeedMul 1.25
/attributes playerstat miningSpeedMul clear
```

## How to Use

Add `attributeslib` to your mod's `modinfo.json` dependencies. These JSON examples use `example` as the mod ID. Put the files under `assets/example/` and update both the path and the `example:` references for your mod.

### New interaction patch

Save this as `patches/mark-stick.json`. The patch adds the item-interaction trigger to sticks. Vintage Story's `addmerge` keeps the stick's existing attributes. `dependsOn` applies the patch only when Tailor's Delight is enabled.

```json
[
  {
    "op": "addmerge",
    "file": "game:itemtypes/resource/stick.json",
    "path": "/attributes",
    "dependsOn": [{ "modid": "tailorsdelight" }],
    "value": { "attributeslibInteractions": ["attributeslib:item-interact"] }
  }
]
```

| Field | What it does |
| --- | --- |
| `dependsOn[].modid` | Applies the Vintage Story patch only when the named mod is enabled. |
| `attributeslibInteractions` | Lists the interaction triggers this item or block allows. The trigger must match the one in your interaction rule. |

Tool patches can also add the `AttributesLibToolTraits` behavior with `speedStat`, `reachStat`, or `durabilityLossStat` lists. See the [Tailor's Delight tool patch](AttributesLib/assets/attributeslib/patches/tailoring-traits.json) for a working example.

### New attribute json

Save this as `config/attributes/quality.json`. It defines a number you can store on an item stack. The `Processing` rule copies it when a supported process replaces the stack. `Placement` and `Breaking` can also copy values between a block and its item form when both support the attribute.

```json
[
  {
    "code": "quality",
    "type": "int",
    "defaultValue": 0,
    "targets": ["ItemStack"],
    "transferPolicies": { "Processing": "Copy" },
    "display": { "name": "Quality", "format": "Number" }
  }
]
```

| Attribute field | What it does |
| --- | --- |
| `code` | Names the attribute. A short code such as `quality` gets the mod's prefix, giving `example:quality`. |
| `type` | Sets the value type. Use `int`, `long`, `float`, `double`, `bool`, or `string`. |
| `defaultValue` | Sets the value read when nothing has been stored. It must match `type`. |
| `targets` | Lists where the value can live. Use `ItemStack`, `Entity`, `Character`, `BlockEntity`, `Block`, `World`, or `All`. |
| `minimum`, `maximum` | Set inclusive limits for numeric values. |
| `transferPolicy` | Sets the fallback rule for carrying a value to an output. Defaults to `Discard`. |
| `transferPolicies` | Overrides the rule for specific operations, such as `"Processing": "Copy"`. |
| `stackingPolicy` | Controls how two item stacks combine. Use `RequireEqual` (default), `WeightedAverage`, `Highest`, `Lowest`, or `Ignore`. The three numeric options require numbers. `Custom` requires C#. |
| `display` | Sets how the value appears in a tooltip. |
| `requiresMods` | Loads the definition only when its mod rules pass. |

The supported `transferPolicies` keys are `Generic`, `Crafting`, `Processing`, `Splitting`, `Merging`, `Placement`, `Breaking`, `Repair`, `Conversion`, `Assembly`, and `Disassembly`. The operation must support attribute transfer.

| Transfer policy | What it does |
| --- | --- |
| `Discard` | Leaves the value off the output. |
| `Copy` | Takes the first eligible input value. |
| `Sum` | Adds the input values. |
| `Average` | Gives each input value equal weight. |
| `WeightedAverage` | Averages the values using each input's weight, such as the number of items used. |
| `Highest` | Takes the largest input value. |
| `Lowest` | Takes the smallest input value. |
| `Custom` | Uses a rule supplied in C#. |

For strings and booleans, JSON transfer rules support `Copy` and `Discard`. The other JSON policies use numbers.

| Display field | What it does |
| --- | --- |
| `name`, `description` | Set the required tooltip label and optional help text. |
| `format` | Controls how the value reads. Use `Number`, `SignedNumber`, `Percentage`, `SignedPercentage`, `Multiplier`, `RelativeMultiplier`, `Boolean`, `Duration`, `Temperature`, or `Text`. A percentage turns `0.25` into `25%`. A relative multiplier turns `1.25` into `+25%`. |
| `precision`, `unit` | Set decimal places (0–8, default 2) and an optional unit after the value. |
| `category`, `categoryOrder`, `order` | Set the group heading and the order of groups and entries. |
| `color`, `colorRules` | Set a color as `#RRGGBB`, or give a list of rules with `color` and optional `minimum` and `maximum`. The first matching rule wins. |
| `hideDefault`, `hideAbsent` | Hide default values or missing values that would show the default. Both start enabled. |
| `useBaseValue`, `extraInfoOnly` | Show the value before bonuses, or show the line only in Extra Info. |
| `valueOnly`, `valueFirst` | Show just the value, or put it before the label. |
| `source`, `sourceAttribute` | Add a fixed source label or read it from a string attribute. |
| `trueText`, `falseText`, `localizeValue` | Set the labels for booleans or look up a `Text` value in the language files. |
| `minimumVisible`, `maximumVisible`, `targets` | Restrict when a line appears by numeric range or target. |

For a standalone tooltip rule in `config/attribute-displays/`, add an `attribute` field naming the value to show. The standalone rule can also use `requiresMods`.

Save this as `config/interactions/mark-stick.json`. Right-clicking with a stick in the air sets its quality to 1. The rule loads only when Tailor's Delight is enabled.

```json
[
  {
    "code": "mark-stick",
    "trigger": "attributeslib:item-interact",
    "action": "attributeslib:set-attribute",
    "parameters": { "target": "heldItem", "attribute": "example:quality", "value": 1 },
    "requirements": {
      "allOf": [{ "predicate": "attributeslib:item-code", "target": "heldItem", "value": "game:stick" }]
    },
    "requiresMods": { "allOf": ["tailorsdelight"] }
  }
]
```



| Interaction field | What it does |
| --- | --- |
| `code` | Gives the rule a unique name in your mod. |
| `trigger` | Picks the action that starts the rule. `attributeslib:item-interact` means using an item in the air. |
| `action`, `parameters` | Pick what the rule does and pass the details. Here `set-attribute` needs the item slot, attribute code, and new value. |
| `requirements` | Checks what must be true in game. Here `predicate` checks the selected `target` against the given `value`. |
| `priority` | Checks higher-priority rules first. Defaults to `0`. |
| `requiresMods` | Checks which mods are enabled before loading the rule. `allOf` requires every listed mod, `anyOf` requires at least one, and `noneOf` requires that none are enabled. |

### Change a trait based on an enabled mod

As an example, my other mod CobbsClasses assigns the Sawyer trait to Workman. In `assets/cobbsclasses/config/traits.json`, its top-level `attributes` give the usual saw bonuses. Each entry in `modifiers` adds or replaces attributes when its `requiresMods` rule passes.

```json
[
  {
    "code": "workman-sawyer",
    "type": "positive",
    "attributes": {
      "sawDurabilityLoss": -0.25,
      "sawSpeedMul": 0.5
    },
    "modifiers": [
      {
        "requiresMods": {
          "anyOf": [
            "immersivewoodworking"
          ]
        },
        "attributes": {
          "boardYieldMul": 0.25,
          "debarkingSpeedMul": 0.5,
          "woodChopSpeedMul": 0.5
        }
      },
      {
        "requiresMods": {
          "noneOf": [
            "immersivewoodworking"
          ]
        },
        "attributes": {
          "axeSpeedMul": 0.25
        }
      }
    ]
  }
]
```

| Immersive Woodworking | Attributes granted by Sawyer |
| --- | --- |
| Enabled | 25% less saw wear, 50% faster block breaking with a saw, 25% more boards, and 50% faster debarking and wood chopping. |
| Disabled | 25% less saw wear, 50% faster block breaking with a saw, and 25% faster block breaking with an axe. |

If a matching modifier repeats an attribute key, its value replaces the earlier value. Modifiers are applied in list order. Put `requiresMods` on the trait itself to make the whole trait conditional.

CobbsClasses reads `modifiers` on class traits. In an AttributesLib attribute definition, `requiresMods` controls whether the whole definition loads.

## Set a player attribute in C#

Reference `AttributesLib.dll`. A player attribute modifier uses an attribute name and a source name. Call this from your server-side player logic to give 25% less wear on supported sewing tools. The bundled Tailor's Delight patch reads this stat. Use the same source each time to update the bonus. To take it away, call `RemoveModifier` with the same stat and source.

```csharp
using AttributesLib;
using AttributesLib.API;
using AttributesLib.PlayerStats;

using Vintagestory.API.Server;

static void ApplyAwlWearBonus(ICoreServerAPI api, IServerPlayer player)
{
    IAttributesAPI? attributes = api.ModLoader.GetModSystem<AttributesLibModSystem>()?.Attributes;
    if (attributes is null)
    {
        return;
    }

    ICharacterAttributeStore stats = attributes.GetCharacterStore(player.Entity);
    stats.SetModifier(PlayerStatCodes.SEWING_DURABILITY_LOSS, "example:careful-sewing", -0.25f, persistent: true);
}
```

For a custom player attribute, use your own name and read its value with `GetEffective` in the code that applies the effect. You can also use that name in a tool patch.

To register a value that lives on an item, block, or entity, call `attributes.Registry.Register` during your mod's `Start`. Set `ExecuteOrder()` higher than AttributesLib's `0.1` so the library starts first. This example registers an item value called `example:grade`.

```csharp
using AttributesLib.Definitions;

attributes.Registry.Register(new AttributeDefinition<int>(
    "example:grade", 0, AttributeTarget.ItemStack, AttributeTransferPolicy.Copy));
```

Use `/attributes inspect held example:quality` to check the JSON example in game. `/attributes list` lists registered values, and `/attributes interactions` lists loaded interaction rules.
