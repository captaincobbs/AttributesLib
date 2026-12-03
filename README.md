# Requirements and debug commands

Copy the files under AttributesLib and AttributesLib.Tests into their matching project folders.

## Built-in predicates

```json
{
  "allOf": [
    {
      "predicate": "attributeslib:item-code",
      "target": "targetItem",
      "value": "game:grain-*"
    },
    {
      "predicate": "attributeslib:item-quantity",
      "target": "heldItem",
      "comparison": "GreaterThanOrEqual",
      "value": 2
    }
  ]
}
```

Each predicate takes a scalar JSON value. The default comparison is Equals and the default target is actor.
String values match case exactly. Code patterns require a domain and accept * and ?.
Boolean and string predicates support Equals and NotEquals. Numeric predicates also support ordering comparisons.
An unavailable target or invalid argument fails the requirement group, including under noneOf.

All predicate names below take the attributeslib: prefix.

| Predicates | Targets and values |
| --- | --- |
| item-code, item-domain, item-type, item-tag | Item slots. Use a code or pattern, domain, Item or Block, or registered tag. |
| item-empty, item-quantity | Item slots. Use a boolean or stack count. An existing empty slot has zero items. |
| item-tool, item-durability | Item slots. Use the EnumTool name or remaining durability points. |
| item-temperature, item-freshness, food-category | Item slots. Use degrees Celsius, freshness from 0 to 1, or the EnumFoodCategory name. |
| block-code, block-tag, block-material | block. Use a code or pattern, registered collectible tag, or EnumBlockMaterial name. |
| entity-code, entity-tag, entity-alive, entity-generation | actor or targetEntity. Use a code or pattern, registered entity tag, boolean, or breeding generation. |
| character-class, game-mode | actor or targetEntity when it is a player. Use the class code or EnumGameMode name. |
| sneaking, hour-of-day, ambient-temperature | actor or targetEntity. Use a boolean, game calendar hour, or degrees Celsius. |
| underground, indoors | actor or targetEntity. Use a boolean. |

Item slots are heldItem, targetItem, activeItem, offhand, armorHead, armorBody, and armorLegs.
During item-on-item interactions, heldItem is the cursor stack and targetItem is the activated slot.
In C#, populate HeldItem, TargetItem, Block, and TargetEntity on AttributeRequirementContext as needed.

- Freshness uses the saved progress through the fresh period. A fresh perishable stack starts at 1.
- A non-perishable item has no freshness value.
- For domestication checks, compare entity-generation against the generation that suits your interaction.
- Underground requires a position below sea level with zero sunlight.
- Indoors uses a fully loaded room with zero exits.

## Debug commands

All commands require the Vintage Story controlserver privilege.
Commands that select a store require a player. List, interactions, and validate also work from the server console.

| Command | Result |
| --- | --- |
| /attributes list [prefix] | List registered attributes, types, and targets. |
| /attributes inspect <target> [attribute] | Show stored, base, and effective values. |
| /attributes modifiers <target> <attribute> | Show modifier sources, operations, values, and priorities. |
| /attributes set <target> <attribute> <json> | Set a registered boolean, string, or scalar numeric attribute. |
| /attributes remove <target> <attribute> | Remove the stored base value. |
| /attributes evaluate <target> <json> | Evaluate an attribute expression. |
| /attributes interactions [trigger] | List registered interactions and priorities. |
| /attributes validate | Check serializers and display targets. |

Targets are held, offhand, actor, block, blockentity, entity, syncedentity, and world.
Block and entity commands use the current selection. Entity selects the private store and syncedentity selects watched data.
Expressions can reference selected, actor, and heldItem. The actor also provides character stats.

```text
/attributes inspect held example:nutrition
/attributes set held example:nutrition 1.15
/attributes evaluate held {"op":"multiply","args":[{"target":"selected","attribute":"example:nutrition"},100]}
/attributes remove held example:nutrition
```
