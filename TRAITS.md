# Traits

Ranges describe the values that have a useful effect in AttributesLib and Vintage Story. For percent bonuses, `0.25` adds 25% and `-0.25` subtracts 25%. Ranges marked **blended** use the final stat, which normally starts at `1`. 

For the Forager’s Gamble traits, use a value of `-1` to reveal the information.

If a description is empty then that means it isn't implemented yet.

## Combat

| Key                      | Valid range    | Requirements| Description                                                                                                   |
| ------------------------ | -------------- | ------------ | ------------------------------------------------------------------------------------------------------------- |
| `weaponDamage`           | `-1` or higher | No | Percent bonus to damage dealt with weapons, including projectiles.                                            |
| `acidResistance`         | `-1` to `1`    | No | Multiplier of acid damage prevented. Negative values increase damage taken.                                   |
| `animalResistance`       | `-1` to `1`    | No | Multiplier of damage from animals prevented. Negative values increase damage taken.                           |
| `animalsDamage`          | `-1` or higher | No | Percent bonus to damage dealt to animals.                                                                     |
| `arrowBreakChance`       | `-1` or higher | No | Percent change to the chance an arrow breaks on impact.                                                       |
| `bareHandDamage`         | `-1` or higher | No | Percent bonus to damage dealt when unarmed.                                                                   |
| `beeResistance`          | `-1` to `1`    | No | Multiplier of damage from bees prevented. Negative values increase damage taken.                              |
| `bludgeoningResistance`  | `-1` to `1`    | No | Multiplier of bludgeoning damage prevented. Negative values increase damage taken.                            |
| `bowDrawSpeed`           | `-1` or higher | No | Percent bonus to bow draw speed.                                                                              |
| `crushingResistance`     | `-1` to `1`    | No | Multiplier of crushing damage, including cave-ins prevented. Negative values increase damage taken.             |
| `damageResistance`       | `-1` to `1`    | No | Multiplier of damage from any source prevented. Negative values increase damage taken.                          |
| `electricityResistance`  | `-1` to `1`    | No | Multiplier of electrical damage prevented. Negative values increase damage taken.                               |
| `fireResistance`         | `-1` to `1`    | No | Multiplier of fire damage prevented. Negative values increase damage taken.                                     |
| `frostResistance`        | `-1` to `1`    | No | Multiplier of frost damage, including freezing prevented. Negative values increase damage taken.                |
| `globalDamage`           | `-1` or higher | No | Percent bonus to damage dealt by the player, regardless of weapon.                                            |
| `gravityResistance`      | `-1` to `1`    | No | Multiplier of gravity damage prevented. Negative values increase damage taken.                                  |
| `fallDamageResistance`   | `-1` to `1`    | No | Alias for gravityResistance                |
| `fallingBlockResistance` | `-1` to `1`    | No | Multiplier of crushing damage from falling blocks or cave-ins prevented. Negative values increase damage taken. |
| `heatResistance`         | `-1` to `1`    | No | Multiplier of heat damage prevented. Negative values increase damage taken.                                     |
| `injuryResistance`       | `-1` to `1`    | No | Multiplier of damage classified as injury prevented. Negative values increase damage taken.                     |
| `knockbackReceived`      | `-1` or higher | No | Percent change to knockback received.                                                                         |
| `knockbackWhileArmor`    | `-1` or higher | No | Percent change to knockback received while wearing armor.                                                     |
| `knockbackWhileBlocking` | `-1` or higher | No | Percent change to knockback received while sneaking with a shield in the offhand.                             |
| `mechanicalResistance`   | `-1` to `1`    | No | Multiplier of damage from mechanical enemies prevented. Negative values increase damage taken.                  |
| `piercingResistance`     | `-1` to `1`    | No | Multiplier of piercing damage prevented. Negative values increase damage taken.                                 |
| `playerResistance`       | `-1` to `1`    | No | Multiplier of damage from other players prevented. Negative values increase damage taken.                       |
| `playersDamage`          | `-1` or higher | No | Percent bonus to damage dealt to other players.                                                               |
| `poisonResistance`       | `-1` to `1`    | No | Multiplier of poison damage prevented. Negative values increase damage taken.                                   |
| `rangedWeaponsAcc`       | `-1` or higher | No | Percent bonus to ranged aiming accuracy.                                                                      |
| `rustedDamage`           | `-1` or higher | No | Percent bonus to damage dealt to rusted enemies.                                                              |
| `rustedPassive`          | `0` or `1`     | No | At `1`, rusted enemies ignore you until you attack them. A hit lets that enemy retaliate for two minutes.     |
| `rustedResistance`       | `-1` to `1`    | No | Multiplier of damage from rusted enemies prevented. Negative values increase damage taken.                      |
| `slashingResistance`     | `-1` to `1`    | No | Multiplier of slashing damage prevented. Negative values increase damage taken.                                 |
| `suffocationResistance`  | `-1` to `1`    | No | Multiplier of suffocation damage prevented. Negative values increase damage taken.                              |

## Crafting

| Key | Valid range | Requirements| Description |
| --- | --- | --- | --- |
| `cuttingSpoilageRate` | — | No |  |
| `fireclayBrickBloomeryBreakReduction` | `-1` to `0` | No | Reduces brick loss when dismantling bloomery parts made from your fireclay bricks. Mixed brick batches average the bonus. |
| `dismantleFurniture` | — | No |  |
| `seasoningSlot` | — | No |  |
| `butcherBonus` | `-1` or higher | `butchering` | Percent bonus to drops from the butcher workstation. |
| `butcherSpeedMul` | `-0.95` or higher | `butchering` | Percent bonus to butchering speed at the workstation. |
| `skinningBonus` | `-1` or higher | `butchering` | Percent bonus to drops when skinning on the butcher hook. |
| `skinningSpeedMul` | `-0.95` or higher | `butchering` | Percent bonus to skinning speed on the butcher hook. |
| `glassworkingSpeedMul` | `-0.95` or higher | `glassmaking` | Percent bonus to active glassworking speed. |
| `spindleSpeedMul` | `-1` or higher | `spinningwheel` | Percent bonus to drop spindle speed. |
| `spinningWheelSpeedMul` | `-1` or higher | `spinningwheel` | Percent bonus to spinning wheel speed. |
| `loomSpeedMul` | `-1` or higher | `spinningwheel` | Percent bonus to loom weaving speed. |
| `boardYieldMul` | `-1` or higher | `immersivewoodworking` | Percent bonus to boards produced when sawing. |
| `debarkingSpeedMul` | `-1` or higher | `immersivewoodworking` | Percent bonus to debarking speed. |
| `woodChopSpeedMul` | `-1` or higher | `immersivewoodworking` | Percent bonus to speed at the chopping log. |
| `plugWorkModifier` | `-1` or higher | `stonequarryrepckfipil` | Percent bonus to progress per hit on a plug and feather. |
| `bloomeryAmountMul` | `-1` or higher | No | Percent bonus to the amount of ore you can load into a bloomery. |
| `bloomeryFuelEfficiency` | `0` or higher | No | Percent bonus to the effective amount of fuel you load into a bloomery. |
| `bloomeryRecoveryAmount` | `0` to `1` | No | Multiplier of the loaded ore returned when a bloomery is broken before completion. |
| `bloomerySpeedMul` | `-0.95` to `99` | No | Percent bonus to the processing speed of a bloomery you light. |
| `canCraftHotItems` | `0` or `1` | No | At `1`, lets you use hot items in crafting. |
| `canHoldHotItems` | `0` or `1` | No | At `1`, lets you handle hot items without heat protection. |
| `chiselExtraVoxels` | Whole numbers `0` to `4096` | No | Extra voxels you can add to a chiseled block before supplying more material. |
| `clayformingPoints` | Whole numbers `-25` or higher | No | Extra voxels from each piece of clay added to a form. |
| `clayBrushSize` | Whole numbers `0` to `2` | No | At `1`, unlocks the 4×4 brush. At `2`, also unlocks the 5×5 brush. |
| `clayFormingSpeedMul` | `-0.9` to `9` | No | Percent bonus to the repeat rate while holding the mouse button over a clay form. |
| `clayRecovery` | `0` to `1` | No | Multiplier of the clay spent that you recover when breaking an unfinished form, rounded down to whole pieces. |
| `labelsFree` | `0` or `1` | No | At `1`, lets you write labels without consuming pigment. |
| `sewingDurabilityLoss` | `-1` or higher | `tailorsdelight` | Percent change to durability spent by sewing tools. |
| `sewingThreadMul` | `-1` or higher | `tailorsdelight` | Percent change to thread and twine consumed while sewing. |
| `potionBrewTime` | `-0.95` or higher | `alchemy` | Percent bonus to brewing speed at an Alchemy cauldron. |
| `potionDuration` | `-1` or higher | `alchemy` | Percent bonus to how long potions last. |
| `potionPenalty` | `-1` to `0` | `alchemy` | Percent change to the penalty from Alchemy potions. Negative values reduce it. |
| `coatingDuration` | `-1` or higher | `alchemy` | Percent bonus to the lifetime of a weapon coating. |
| `fishTrapSpeedMul` | `-0.95` or higher | `ithaniaexpandedfishing` | Percent bonus to the rate at which fish traps you set can catch fish. |
| `fishingDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by fishing tools. |
| `millingSpeedMul` | `-1` or higher | No | Percent bonus to manual milling speed. |
| `pigmentCostReduction` | `-1` or higher | No | Percent change to pigment consumed when drawing. Negative values reduce the cost. |
| `potterySpeedMul` | `-0.95` to `99` | No | Percent bonus to the firing speed of pit and beehive kilns you light. |
| `workItemCoolingReduction` | `0` to `1` | No | Multiplier by which workpiece cooling is reduced while you work it. |

## Equipment

| Key | Valid range | Requirements| Description |
| --- | --- | --- | --- |
| `armorDurabilityLoss` | `-1` or higher | No | Percent change to durability lost by armor when hit. |
| `clothesPaintMul` | — | No |  |
| `clothesProfessionBonus` | — | No |  |
| `shieldDurabilityLoss` | `-1` or higher | No | Percent change to durability lost by shields. |
| `armorFlatProtection` | `-1` or higher | No | Percent bonus to the flat damage reduction provided by armor. |
| `armorHealingAffectedness` | `-1` or higher | No | Percent change to armor’s healing penalty. |
| `armorHungerAffectedness` | `-1` or higher | No | Percent change to armor’s extra hunger cost. |
| `armorProtection` | `-1` or higher | No | Percent bonus to the relative damage reduction provided by armor. |
| `armorRangedAffectedness` | `-1` or higher | No | Percent change to armor’s ranged accuracy and draw-speed penalties. |
| `armorWalkSpeedAffectedness` | `-1` or higher | No | Percent change to the movement penalty from armor. |
| `clothingDurabilityLoss` | `-1` or higher | No | Percent change to the rate at which clothing condition wears down. |
| `clothingRepairEfficiency` | `-1` or higher | No | Percent bonus to condition restored when repairing clothes. |
| `extraTemperingDurability` | `-1` or higher | No | Percent bonus to the extra durability granted by tempering. |
| `quenchingShatterChance` | `-1` to `1` | No | Flat change to the chance an item shatters during quenching. `-0.1` subtracts 10 percentage points. |
| `repairEfficiency` | `-1` or higher | No | Percent bonus to condition or durability restored by wearable repairs. |
| `sharpeningDurabilityLoss` | `-1` or higher | No | Percent change to durability spent at the grinding wheel. |
| `sharpeningMax` | Any finite float | No | Flat change to the grinding wheel’s maximum sharpening bonus. |
| `shieldBlockChance` | `-1` or higher | No | Percent bonus to the chance your shield blocks a hit. |
| `shieldProtection` | `-1` or higher | No | Percent bonus to the damage absorbed when your shield blocks. |

## Food

| Key                  | Valid range          | Requirements| Description                                                                                      |
| -------------------- | -------------------- | ---------------------------------- | ------------------------------------------------------------------------------------------------ |
| `foodBuffRate`       | —                    | No |                                                                                                  |
| `hideMealSafety`     | `0` or `1` (blended) | `foragersgamble`                   | At `0`, reveals meal safety. At `1`, uses Forager’s Gamble’s usual hiding rules.                 |
| `hideNutritionInfo`  | `0` or `1` (blended) | `foragersgamble`                   | At `0`, reveals nutrition information. At `1`, uses Forager’s Gamble’s usual hiding rules.       |
| `hideCraftingInfo`   | `0` or `1` (blended) | `foragersgamble`                   | At `0`, reveals crafting information. At `1`, uses Forager’s Gamble’s usual hiding rules.        |
| `basicFoodSatiety`   | `-1` or higher       | No | Percent change to satiety from basic foods, including single ingredients and plain cooked foods. |
| `crockFreshness`     | `0` or higher        | No | Percent bonus to the shelf life of food in crocks you seal.                                      |
| `foodDecayRate`      | `-0.99` to `0`       | No (supports `aculinaryartillery`) | Percent change to spoilage rate for food you cook. Negative values slow spoilage.                |
| `foodExtraServings`  | `0` or higher        | No (supports `aculinaryartillery`) | Percent bonus to servings or items produced when cooking.                                        |
| `nutritionDecayRate` | `-1` or higher       | No | Percent change to the rate nutrition bars decay.                                                 |
| `rawFoodSatiety`     | `-1` or higher       | No | Percent change to satiety from raw ingredients.                                                  |
| `spoiltFoodPenalty`  | `0` to `1`           | No | Multiplier of the hunger penalty removed when you eat spoiled food.                                |

## Gathering

| Key                         | Valid range       | Requirements| Description                                                                      |
| --------------------------- | ----------------- | -------------------------------------- | -------------------------------------------------------------------------------- |
| `animalHarvestingTime`      | `-1` or higher    | No | Percent change to the time it takes to harvest an animal.                        |
| `charcoalYieldMul`          | `-1` or higher    | No | Percent bonus to charcoal when collecting it.                                    |
| `clayYieldMul`              | `-1` or higher    | No | Percent bonus to clay gathered from deposits.                                    |
| `mushroomYieldMul`          | `-1` or higher    | No | Percent bonus to mushrooms gathered.                                             |
| `saplingYieldMul`           | `-1` or higher    | No | Percent bonus to sapling drops.                                                  |
| `stickYieldMul`             | `-1` or higher    | No | Percent bonus to stick drops.                                                    |
| `wildCropDropRate`          | `-1` or higher    | No | Percent bonus to the drop rate of wild crops.                                    |
| `animalAllYieldMul`         | `-1` or higher    | No | Percent bonus to all drops from harvesting animals.                              |
| `animalBoneYieldMul`        | `-1` or higher    | No | Percent bonus to bones from harvesting animals.                                  |
| `animalFatYieldMul`         | `-1` or higher    | No | Percent bonus to fat from harvesting animals.                                    |
| `animalHideYieldMul`        | `-1` or higher    | No | Percent bonus to hides from harvesting animals.                                  |
| `animalMeatYieldMul`        | `-1` or higher    | No | Percent bonus to meat from harvesting animals.                                   |
| `animalSeekingRange`        | `-1` or higher    | No | Percent change to the range at which animals detect you.                         |
| `berryYieldMul`             | `-1` or higher    | No | Percent bonus to berries picked from bushes.                                     |
| `canSalvageMetal`           | `0` or `1`        | No | At `1`, lets you recover components from slain mechanical enemies.               |
| `cropDropRate`              | `-1` or higher    | No | Percent bonus to drops from harvested crops.                                     |
| `cuttingGrowthRate`         | `-0.95` or higher | No | Percent change to the rooting speed of fruiting bush cuttings you plant. |
| `cuttingYieldMul`           | `-1` or higher    | No | Percent bonus to cuttings collected from fruiting bushes and fruit trees.        |
| `domesticatedAnimalNoFlee`  | `0` or `1`        | No | At `1`, domesticated non-predators stop fleeing from you unless you attack them. |
| `eggYieldMul`               | `-1` or higher    | No | Percent bonus to eggs collected from egg boxes.                                  |
| `fertilizerEfficiency`      | `-1` or higher    | No | Percent bonus to nutrients added when you apply fertilizer.                      |
| `fishMeatYieldMul`          | `-1` or higher    | No | Percent bonus to meat produced when filleting fish.                              |
| `flowerYieldMul`            | `-1` or higher    | No | Percent bonus to flowers gathered.                                               |
| `fruitYieldMul`             | `-1` or higher    | No | Percent bonus to fruit picked from trees.                                        |
| `grassYieldMul`             | `-1` or higher    | No | Percent bonus to grass harvested.                                                |
| `harvestSpeedMul`           | `-0.95` to `19`   | No | Percent bonus to the speed of supported hand-harvesting interactions.            |
| `honeycombYieldMul`         | `-1` or higher    | No (supports `fromgoldencombs`)        | Percent bonus to honeycomb collected from hives.                                 |
| `logYieldMul`               | `-1` or higher    | No | Percent bonus to logs gathered.                                                  |
| `mechanicalSalvageYieldMul` | `-1` or higher    | No | Percent bonus to drops from slain mechanical enemies.                            |
| `milkYieldMul`              | `-1` or higher    | No | Percent bonus to milk collected.                                                 |
| `panningLuck`               | `0` or higher     | No | Extra loot rolls per pan. The Multiplieral part is the chance of one more roll.    |
| `panningSpeedMul`           | `-0.99` or higher | No | Percent bonus to panning speed.                                                  |
| `peatYieldMul`              | `-1` or higher    | No | Percent bonus to peat dug.                                                       |
| `reedsYieldMul`             | `-1` or higher    | No | Percent bonus to reeds gathered.                                                 |
| `resinYieldMul`             | `-1` or higher    | No | Percent bonus to resin collected.                                                |
| `rustedSalvageYieldMul`     | `-1` or higher    | No | Percent bonus to drops when harvesting rusted enemies.                           |
| `seedYieldMul`              | `-1` or higher    | No | Percent bonus to seeds collected from crops.                                     |
| `stoneYieldMul`             | `-1` or higher    | No | Percent bonus to stone gathered.                                                 |
| `wateringConsumption`       | `-1` or higher    | No | Percent change to water consumed when watering.                                  |
| `wildAnimalNoFlee`          | `0` or `1`        | No | At `1`, wild non-predators stop fleeing from you unless you attack them.         |
| `wildAnimalPassive`         | `0` or `1`        | No | At `1`, wild predators ignore you until you attack them.                         |
| `wormYieldMul`              | `-1` or higher    | No (supports `ithaniaexpandedfishing`) | Percent bonus to worms collected.                                                |

## Inventory

| Key | Valid range | Requirements| Description |
| --- | --- | --- | --- |
| `storageVesselExtraSlots` | Whole numbers `0` to `64` | No | Extra slots in storage vessels you shape. |
| `potteryFoodPreservation` | `-1` to `0` | No | Percent reduction to food perish speed in crocks and storage vessels you shape. Nested bonuses multiply. |
| `potteryHeatRate` | `0` to `9` | No | Percent bonus to firepit heating speed for cooking pots and crucibles you shape. |
| `animalInventoryMultiplier` | `0` or higher | No | Percent bonus to storage slots on mounts you equip. |
| `backpackInventoryMultiplier` | `0` or higher | No | Percent bonus to the storage slots provided by equipped bags. |
| `vehicleInventoryMultiplier` | `0` or higher | No | Percent bonus to storage slots on vehicles you equip. |

## Movement

| Key | Valid range | Requirements| Description |
| --- | --- | --- | --- |
| `boatSpeed` | `-1` or higher | No | Percent bonus to boat speed while you steer. |
| `jumpHeightMul` | `-1` or higher | No | Percent bonus to jump height. |
| `mountSpeed` | `-1` or higher | No | Percent bonus to mount speed while you ride. |
| `moveSpeed` | — | No |  |
| `roadSpeedBonus` | `-1` or higher | No | Percent change to the speed bonus granted by fast surfaces such as roads. |
| `sneakSpeed` | `-1` to `1` | No | Negative values close the gap between sneaking and walking. At `-1`, sneak speed equals walk speed. |
| `swimSpeed` | `-1` or higher | No | Percent bonus to horizontal swimming speed. |
| `vehicleMovespeed` | `-1` or higher | No | Percent bonus to the speed of mounts and boats you control. |
| `walkspeed` | `-1` or higher | No | Percent bonus to walking speed. |

## Survival

| Key | Valid range | Requirements| Description |
| --- | --- | --- | --- |
| `hotTemperatureRange` | — | No |  |
| `temporalGearTLRepairCost` | Whole-number offsets | No | Flat change to the number of temporal gears needed to repair a translocator. |
| `breathCapacity` | `-0.99` or higher | No | Percent bonus to breath capacity. |
| `coldTemperatureRange` | Any finite float | No | Degrees Celsius by which your minimum comfortable temperature is lowered. |
| `darkvisionStrength` | `0` to `1` | No | Multiplier of darkness removed by darkvision. At `1`, the effect reaches full strength. |
| `dryingSpeedMul` | `-1` or higher | No | Percent bonus to the rate your character dries off. |
| `environmentStabilityChange` | Any finite float | No | Flat change to temporal stability per second. `-0.008` removes 0.8 percentage points per second. |
| `environmentStabilityResistance` | `0` to `1` | No | Multiplier of environmental temporal stability loss prevented. |
| `hallucinationResistance` | `0` to `1` | No | Multiplier of food-induced hallucination buildup prevented. |
| `hallucinogenPenalty` | `-1` or higher | No | Percent change to hallucination buildup when consuming hallucinogenic food. |
| `healingItemEffectiveness` | `-1` or higher | No | Percent bonus to health restored by healing items. |
| `healingItemSpeedMul` | `-0.95` to `19` | No | Percent bonus to the speed of using healing items. |
| `healthRegenFlat` | Any finite float | No | Extra health regenerated per in-game hour while natural regeneration is active. |
| `healthRegenRate` | `-1` or higher | No | Percent bonus to the natural health regeneration rate. |
| `hungerDamageResistance` | `-1` to `1` | No | Multiplier of damage from starvation prevented. Negative values increase damage taken. |
| `hungerrate` | `-1` or higher | No | Percent change to hunger drain. |
| `intoxicationPenalty` | `-1` or higher | No | Percent change to intoxication gained from consuming alcohol. |
| `maxHealthmul` | `-0.99` or higher | No | Percent bonus to base maximum health. |
| `maxHungerMul` | `-0.99` or higher | No | Percent bonus to maximum satiety. |
| `sprintHungerRate` | — | No |  |
| `stabilityFromGears` | `-1` or higher | No | Percent change to stability restored by using a temporal gear on yourself. |
| `stabilityLossResistance` | `0` to `1` | No | Multiplier of passive temporal stability loss prevented. |
| `stabilityPassiveRecovery` | `-1` or higher | No | Percent change to passive temporal stability recovery. |
| `stabilityResistDuringStorm` | `0` to `1` | No | Multiplier of passive temporal stability loss prevented during a storm. |
| `stabilityDamageResistance` | `0` to `1` | No | Multiplier of damage from low temporal stability prevented. |
| `stabilityWarpingResist` | `0` to `1` | No | Multiplier of temporal glitch and world-warp effects suppressed. |
| `wetResistance` | `0` to `1` | No | Multiplier of the cold penalty from wetness prevented. |

## Tools

| Key | Valid range | Requirements| Description |
| --- | --- | --- | --- |
| `axeDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by axes. |
| `axeReach` | Any finite float (blocks) | No | Extra blocks of reach when using axes. |
| `axeSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with axes. |
| `bladeDamage` | — | No |  |
| `bladeDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by blades. |
| `bowDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by bows. |
| `chiselDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by chisels. |
| `chiselReach` | Any finite float (blocks) | No | Extra blocks of reach when using chisels. |
| `chiselSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with chisels. |
| `clubDamage` | — | No |  |
| `clubDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by clubs. |
| `fishingReach` | Any finite float (blocks) | No | Extra blocks of reach when using fishing tools. |
| `fishingSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with fishing tools. |
| `hammerDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by hammers. |
| `hammerReach` | Any finite float (blocks) | No | Extra blocks of reach when using hammers. |
| `hammerSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with hammers. |
| `hoeDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by hoes. |
| `hoeReach` | Any finite float (blocks) | No | Extra blocks of reach when using hoes. |
| `hoeSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with hoes. |
| `inkDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by ink tools. |
| `knifeDamage` | — | No |  |
| `knifeDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by knives. |
| `pickaxeDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by pickaxes. |
| `pickaxeReach` | Any finite float (blocks) | No | Extra blocks of reach when using pickaxes. |
| `pickaxeSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with pickaxes. |
| `sawDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by saws. |
| `sawReach` | Any finite float (blocks) | No | Extra blocks of reach when using saws. |
| `sawSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with saws. |
| `scytheDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by scythes. |
| `scytheReach` | Any finite float (blocks) | No | Extra blocks of reach when using scythes. |
| `scytheSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with scythes. |
| `shieldDamage` | — | No |  |
| `shovelDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by shovels. |
| `shovelReach` | Any finite float (blocks) | No | Extra blocks of reach when using shovels. |
| `shovelSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with shovels. |
| `spearDamage` | — | No |  |
| `spearDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by spears. |
| `tongsDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by tongs. |
| `tongsReach` | Any finite float (blocks) | No | Extra blocks of reach when using tongs. |
| `tongsSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with tongs. |
| `toolDamage` | — | No |  |
| `toolReach` | Any finite float (blocks) | No | Extra blocks of interaction reach with supported tools. |
| `wormgrunterDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by worm grunters. |
| `wormgrunterReach` | Any finite float (blocks) | No | Extra blocks of reach when using worm grunters. |
| `wormgrunterSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with worm grunters. |
| `wrenchDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by wrenches. |
| `wrenchReach` | Any finite float (blocks) | No | Extra blocks of reach when using wrenches. |
| `wrenchSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with wrenches. |
| `writingDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by writing tools. |
| `writingReach` | Any finite float (blocks) | No | Extra blocks of reach when using writing tools. |
| `globalReach` | Any finite float (blocks) | No | Extra blocks of block interaction reach. |
| `globalDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by supported tools and weapons. |
| `toolDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by tools. |
| `weaponDurabilityLoss` | `-1` or higher | No | Percent change to durability spent by weapons. |
| `workInProgress` | — | No |  |
| `globalSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with supported tools. |
| `miningSpeedMul` | `-1` or higher | No | Percent bonus to vanilla mining speed. |
| `toolSpeedMul` | `-1` or higher | No | Percent bonus to block-breaking speed with supported tools. |

## Trading

| Key | Valid range | Requirements| Description |
| --- | --- | --- | --- |
| `canMerchantRelation` | — | No |  |
| `merchantBuyModifier` | `-1` or higher | No | Percent change to the price you pay traders. |
| `merchantSellModifier` | `-1` or higher | No | Percent change to the amount traders pay you. |

## Vanilla

| Key | Valid range | Requirements| Description |
| --- | --- | --- | --- |
| `animalLootDropRate` | `-1` or higher | No | Percent bonus to animal harvest drops. |
| `bowDrawingStrength` | `-1` or higher | No | Percent bonus to launch speed for bows, slings, thrown spears, and fishing casts. |
| `maxhealthExtraPoints` | Any finite float (health points) | No | Flat bonus to maximum health. |
| `mechanicalsDamage` | `-1` or higher | No | Percent bonus to damage dealt to mechanical enemies. |
| `oreDropRate` | Any finite float | No | Extra ore drop chance when mining. `0.25` adds a 25% chance for one more ore. |
| `rangedWeaponsDamage` | `-1` or higher | No | Percent bonus to ranged weapon damage. |
| `rangedWeaponsSpeed` | `-1` or higher | No | Percent bonus to ranged weapon handling speed. |
| `rustyGearDropRate` | `-1` or higher | No | Percent bonus to the drop rate of rusty gears. |
| `vesselContentsDropRate` | `-1` or higher | No | Percent bonus to loot from cracked vessels. |

## Other Mods

| Key | Valid range | Requirements| Description |
| --- | --- | --- | --- |
| `carcassDrainRate` | `-1` or higher | `butchering` | Percent bonus to the rate a carcass drains on a butcher hook. |
| `coatRaw` | `0` or `1` | `alchemy` |  |
| `eatReagents` | `0` or `1` | `alchemy` |  |
| `heavyCarryMovespeedAffectedness` | `-1` or higher | `butchering` | Percent change to your walking speed while carrying a heavy carcass. |
| `poisonPenalty` | — | `alchemy` |  |
| `ruinedCarcassPenalty` | `-1` to `0` | `butchering` for carried carcasses | Reduces the vanilla yield penalty from crushing, acid, or other damaging kills when dressing or butchering. |
| `trackdecay` | `-0.99` or higher | `footprints` | Percent change to how long your footprints last. |
