# Making cards

Every card of the game is one entry in `Assets/Cards/Data/cards.json`. Most cards need no code: an entry names ready-made **blocks** and gives them settings. A new kind of effect needs a new block in C#.

## The parts of a card

| Part | Fields | Notes |
|---|---|---|
| Identity | `image_code`, `name`, `description` | `image_code` is the unique id (letters, digits, `-`, `_`, at most 16). `name` must be unique too: decks, fusion lists and logs use it. `description` is the text the player reads; the engine never reads it. |
| Stats | `stats.atk`, `stats.def`, `stats.level`, `stats.attribute`, `stats.monster_type` | Monsters only. Attribute is one of LIGHT, DARK, EARTH, WATER, FIRE, WIND. |
| Category and kind | `stats.category`, `stats.card_type`, `stats.monster_kind` | Category is Monster, Spell or Trap. A monster's kind is Normal, Effect, Fusion or Ritual. `card_type` is `"<Type> / <kind>"` for a monster, or one of `Spell (Normal)`, `Spell (Quick-Play)`, `Spell (Continuous)`, `Spell (Equip)`, `Spell (Field)`, `Spell (Ritual)`, `Trap (Normal)`, `Trap (Counter)`, `Trap (Continuous)`. |
| Effects | `effects`: a list of `{ "block": ..., settings }` | Empty for a Normal monster. The blocks of a Spell or Trap run in order when it resolves. |
| Triggers | `trigger` on one effect entry | The block runs by itself when the event happens (`"flip"`, `"yourStandby"`, ...), instead of being activated. |
| Windows | `window` (and `windowSeat`) on an effect entry | The card is activated by its player, but only at that moment (`"attackDeclared"` with `"windowSeat": "foe"` = when an opponent attacks). |
| Traits | a block of kind "trait" | A lasting property of the card, not an action: pierces Defense, attacks directly, is a Fusion Monster, shows a hand... |

`CardValidator` checks the file: unknown blocks, bad kinds, duplicate codes or names, fusion materials that do not exist. `CardValidatorTests` runs it on the shipped cards, so run `dotnet test` after every change.

## One example per card type

**Normal monster** (no effects):

```json
{ "image_code": "N04", "name": "Earth Warrior 3", "description": "A plain EARTH Warrior monster with no effect.",
  "stats": { "category": "Monster", "card_type": "Warrior / Normal", "attribute": "EARTH", "level": 3, "atk": 1200, "def": 900,
             "monster_kind": "Normal", "monster_type": "Warrior" },
  "effects": [] }
```

**Effect monster with a trigger** (the block runs when the card is flipped face-up):

```json
{ "image_code": "E02", "name": "Flip Return Scout", "description": "Flip: return 1 monster on the field to its owner's hand.",
  "stats": { "category": "Monster", "card_type": "Winged Beast / Effect", "attribute": "WIND", "level": 3, "atk": 700, "def": 1300,
             "monster_kind": "Effect", "monster_type": "Winged Beast" },
  "effects": [ { "block": "ReturnToHand", "side": "all", "count": 1, "trigger": "flip" } ] }
```

**Effect monster with a trait** (`"effects": [ { "block": "PiercingAttacker" } ]`: damage goes through a Defense Position monster).

**Spell**, activated from the hand or the field:

```json
{ "image_code": "S04", "name": "Clear Backrow", "description": "Destroy 1 Spell or Trap Card on the field.",
  "stats": { "category": "Spell", "card_type": "Spell (Quick-Play)" },
  "effects": [ { "block": "DestroySpellTrap", "side": "all", "kind": "any", "count": 1 } ] }
```

**Equip Spell**: `"card_type": "Spell (Equip)"`, `"effects": [ { "block": "Equip", "atk": 500 } ]`.

**Trap with a window** (it can only be activated when an opponent attacks):

```json
{ "image_code": "T01", "name": "Halt", "description": "When an opponent's monster attacks: end the Battle Phase.",
  "stats": { "category": "Trap", "card_type": "Trap (Counter)" },
  "effects": [ { "block": "NegateAttack", "window": "attackDeclared", "windowSeat": "foe" } ] }
```

**Fusion Monster** (lives in the Extra Deck; the `name` setting lists its materials, separated by `|`) and the Spell that makes it:

```json
{ "image_code": "F01", "name": "Merged Knight", "description": "Earth Warrior 3 + Fire Pyro 3",
  "stats": { "category": "Monster", "card_type": "Warrior / Fusion", "attribute": "EARTH", "level": 6, "atk": 2400, "def": 1800,
             "monster_kind": "Fusion", "monster_type": "Warrior" },
  "effects": [ { "block": "FusionMonster", "name": "Earth Warrior 3|Fire Pyro 3" } ] }

{ "image_code": "S08", "name": "Merge", "description": "...", "stats": { "category": "Spell", "card_type": "Spell (Normal)" },
  "effects": [ { "block": "FusionSummon" } ] }
```

## Every ready-made block

Generated from the engine source by `BlockTableTests` (the check fails when this table is stale; the Explicit test `WriteBlockTable` writes it again). "Its own settings" are the settings the block's code reads; a setting it does not read is ignored.

The `RevealHand` trait (a hand is shown while the card is face-up) has a known issue: **a hand shown by a card is not mirrored to other machines yet; the full-information lockstep path is unaffected** (`Docs/project-status.md`, Known issues).

<!-- block-table:begin -->
Settings every block accepts: `alsoInChain`, `costDiscard`, `costHalfLife`, `costLife`, `costTribute`, `costTributeSelf`, `oncePerTurn`, `onlyAttackPosition`, `onlyDefensePosition`, `onlySelf`, `trigger`, `turns`, `window`, `windowSeat`.

| Block | Kind | Its own settings |
|---|---|---|
| `ActivateIfFoeLifeAtMost` | effect | `amount` |
| `AttackCost` | trait | `amount` |
| `AttackNeedsTribute` | trait | none |
| `AttacksFromDefense` | trait | none |
| `AttacksPerTurn` | trait | `amount` |
| `BanishesInBattle` | trait | none |
| `BattleBonus` | trait | `atk`, `attribute`, `def`, `mode`, `monsterType` |
| `BlocksAllAttacks` | trait | none |
| `BlocksAttacks` | trait | none |
| `BlocksHighLevelAttackers` | trait | `amount` |
| `BlocksStrongAttackers` | trait | `amount` |
| `BlocksTributes` | trait | none |
| `BoostAtk` | effect | `amount`, `mode` |
| `BoostMonsters` | effect | `atk`, `count`, `def`, `destroyAtEnd`, `mode`, `monsterType`, `per`, `side` |
| `BoostSelf` | effect | `atk`, `def` |
| `CannotBeNegated` | trait | none |
| `ChangeLife` | effect | `amount`, `count`, `mode`, `mode2`, `per`, `side` |
| `ChangeMonsterPosition` | effect | `count`, `mode`, `side` |
| `ChooseOpponentSeat` | effect | `mode` |
| `ContinuousAura` | trait | `atk`, `atkPerCounter`, `attribute`, `def`, `mode`, `mode2`, `monsterType`, `monsterTypes`, `name`, `per`, `position`, `sameName`, `side` |
| `DefenseAfterAttack` | trait | none |
| `DestroyMonsters` | effect | `count`, `damageBoth`, `faceUp`, `level`, `lowestAtk`, `mode2`, `monsterType`, `requiresName`, `side` |
| `DestroySelf` | effect | `mode` |
| `DestroySpellTrap` | effect | `count`, `faceDown`, `faceUp`, `flipCheck`, `kind`, `mode`, `side` |
| `DestroySummoned` | effect | `amount`, `maxAtk`, `mode`, `per` |
| `DestroysBattlers` | trait | `monsterType` |
| `DestroysEquips` | trait | none |
| `DirectAttack` | trait | none |
| `DirectAttackIfOnlyAttributes` | trait | `attribute` |
| `DiscardFromOpponent` | effect | `count`, `mode` |
| `DiscardMonsters` | effect | `count` |
| `DiscardRandom` | effect | none |
| `DismissSummoned` | trait | `amount` |
| `DoNothing` | effect | none |
| `DoomsAttacker` | trait | `exceptType` |
| `DrawCards` | effect | `amount`, `discard`, `optional`, `side` |
| `Equip` | effect | `amount`, `atk`, `atkPerCounter`, `attribute`, `def`, `exceptType`, `mode`, `mode2`, `monsterType`, `name`, `per`, `side` |
| `FieldAura` | trait | `atk`, `atkPerCounter`, `attribute`, `def`, `monsterType`, `monsterTypes`, `name`, `per`, `position` |
| `ForceDraw` | effect | `count`, `mode` |
| `ForceTribute` | effect | `count` |
| `ForcesFaceUp` | trait | none |
| `FreeSummonWhenOutnumbered` | trait | none |
| `FusionMonster` | trait | `name` |
| `FusionSubstitute` | trait | none |
| `FusionSummon` | effect | none |
| `LastingRule` | trait | `amount`, `mode`, `monsterType` |
| `LocksAttackerNextTurn` | trait | `exceptType` |
| `LookAtHand` | effect | `mode` |
| `MillDeck` | effect | `count` |
| `NegateAction` | effect | `mode` |
| `NegateAttack` | effect | none |
| `NegateSpell` | effect | `kind`, `mode`, `onlyFoeTurn`, `side` |
| `NegatesFlipEffects` | trait | none |
| `NegatesSpells` | trait | none |
| `NegatesTraps` | trait | none |
| `NoBattleDamage` | effect | none |
| `NoDirectAttack` | trait | none |
| `PayOrDestroy` | effect | `amount`, `mode` |
| `PayToReturnToDeck` | effect | `amount` |
| `PiercingAttacker` | trait | none |
| `QuickEffect` | trait | none |
| `ReduceSelf` | effect | `amount` |
| `ReduceStats` | effect | `amount` |
| `RefreshHands` | effect | `amount`, `side` |
| `RemoveForDamage` | effect | `amount`, `count`, `mode` |
| `RemoveFromGraveyards` | effect | `count`, `mode`, `optional`, `side` |
| `RequireFaceUp` | effect | `name` |
| `ReturnFromGraveyard` | effect | `kind` |
| `ReturnToHand` | effect | `count`, `optional`, `side` |
| `ReturnsAttacker` | trait | none |
| `ReturnsToHandAtEnd` | trait | none |
| `Reusable` | trait | none |
| `RevealFaceDown` | effect | `side` |
| `RevealHand` | trait | `mode` |
| `RevealOpponentMonsters` | effect | none |
| `ReviveWithLink` | effect | `mode` |
| `RitualMonster` | trait | none |
| `RitualSummon` | effect | `amount`, `name` |
| `SearchDeck` | effect | `kind`, `maxAtk`, `maxDef`, `mode`, `name`, `optional` |
| `ShieldsFromTargets` | trait | `monsterType` |
| `SkipDraw` | effect | `side` |
| `SpecialSummonProcedure` | trait | `attribute`, `count`, `fromHand`, `mode`, `monsterType`, `name` |
| `StatPassive` | trait | `atk`, `atkPerCounter`, `def`, `monsterType`, `name`, `per` |
| `StayForTurns` | effect | none |
| `SummonFromDeck` | effect | `attribute`, `levelFromCost`, `levelOffset`, `maxAtk`, `mode`, `monsterType`, `optional`, `position` |
| `SummonFromExtraDeck` | effect | `mode` |
| `SummonFromGraveyard` | effect | `mode`, `mode2`, `side` |
| `SummonFromHand` | effect | `count`, `monsterType`, `requiresName` |
| `SummonNamed` | effect | `mode`, `name`, `requiresName` |
| `SummonNamedFromGraveyard` | effect | `name`, `optional` |
| `SummonOnlyBy` | trait | `name` |
| `SummonSameName` | effect | `count`, `mode` |
| `SummonToken` | effect | `atk`, `attribute`, `def`, `mode`, `monsterType`, `name`, `optional` |
| `SwapAtkDef` | effect | none |
| `SwitchControl` | effect | none |
| `SwitchTypeToDefense` | effect | `monsterType` |
| `TakeControl` | effect | `mode`, `monsterType` |
| `TakeFromGraveyard` | effect | `amount`, `count`, `maxAtk` |
| `UnaffectedBySpells` | trait | `name` |
| `Unattackable` | trait | `name` |

Trigger words (`trigger`): `flip`, `sentByBattle`, `yourStandby`, `ownStandby`, `teamStandby`, `youDraw`, `directDamage`, `sentToGraveyard`, `foeAttacks`, `sentFromDeck`, `foeStandby`, `faceUp`, `victimStandby`, `normalSummoned`, `attacks`, `controlChanged`, `killedInBattle`, `ownEndPhase`, `ownHandDiscard`, `foeDrawsOutside`, `equipFoeStandby`, `foeEndPhase`, `discardedByFoe`, `summonedFromGraveyard`, `anyStandby`, `equipOwnerStandby`, `anyNormalSummon`, `graveyardStandby`, `changedToAttack`, `changedToDefense`, `lifeGained`, `foeDiscard`, `anyToGraveyard`, `damageInflicted`, `sentToGraveyardAnywhere`, `summoned`, `destroyed`.

Window words (`window`): `directDamage`, `attackDeclared`, `monsterLeftField`, `destroyedInBattle`, `monsterSet`, `summoned`, `trapDestroyed`, `damageTaken`, `handDiscard`, `drawnOutside`, `monsterReturned`, `equipAttached`, `spellDestroyed`.

| Setting | Meaning |
|---|---|
| `block` | which building block: "ChangeLife", "DestroyMonsters"... |
| `side` | whose cards / life points: "you", "opponent", "all" |
| `mode` | block-specific word: "gain" / "damage", "attack" / "defense" / "toggle", "return"... |
| `amount` | life points, number of cards to draw, level of a trait... |
| `count` | how many cards are chosen; 0 = all of them |
| `discard` | cards to discard afterwards |
| `per` | "monsterOnField": the amount is multiplied by the monsters on the field |
| `kind` | "spell", "trap" or "any" |
| `name` | a card name |
| `monsterType` | only monsters of this type |
| `faceUp` | only face-up cards |
| `lowestAtk` | only the monsters with the lowest ATK |
| `flipCheck` | flip the chosen card face-up first, and only destroy it if it is the right kind |
| `damageBoth` | after destroying: both teams take damage equal to the destroyed monster's ATK |
| `requiresName` | can only be activated while you control a face-up monster with this name |
| `costLife` | pay this many life points |
| `costDiscard` | discard this many OTHER cards from your hand |
| `costTribute` | offer this many of your monsters as a Tribute |
| `costHalfLife` | pay half of your team's life points |
| `costTributeSelf` | offer THIS card as a Tribute: it must be face-up on the field |
| `onlyFoeTurn` | the effect can only be used while it is the turn of a player of the other team |
| `window` | "directDamage", "attackDeclared"...: the card is activated by the player, but only in this window |
| `alsoInChain` | a card with a window that may also answer a link of a chain |
| `windowSeat` | "own" = only for the TEAM the event belongs to, "foe" = only for the other team, empty = any seat |
| `turns` | the card stays on the field for this many of the opponent's turns |
| `trigger` | "flip", "sentByBattle", "yourStandby", "ownStandby", "youDraw", "directDamage" |
| `atk` | ATK bonus |
| `def` | DEF bonus |
| `atkPerCounter` | ATK added for every Counter on the card |
| `attribute` | only monsters of this attribute |
| `exceptType` | NOT monsters of this type |
| `monsterTypes` | only monsters of one of these types, written "Dinosaur\|Zombie\|Rock" |
| `fromHand` | a Special Summon procedure that may also use monsters in the hand |
| `mode2` | a second block-specific word |
| `onlyDefensePosition` | a trigger that works only while the monster is face-up in Defense Position |
| `onlySelf` | a trigger of "damageInflicted" that counts only when this very card inflicted the damage |
| `faceDown` | only face-down cards |
| `maxDef` | only monsters with this DEF or less |
| `onlyAttackPosition` | a trigger that works only while the monster is face-up in Attack Position |
| `maxAtk` | only monsters with this ATK or less |
| `level` | only monsters of this Level |
| `position` | "attack": the monster is summoned face-up in Attack Position without asking; in an aura: only monsters in this position |
| `sameName` | an aura that only works for monsters that share their name with another monster on the field |
| `destroyAtEnd` | the monsters this card changed are destroyed in the End Phase |
| `optional` | "you may": the player can choose not to do it |
| `levelFromCost` | the monster must have the level of the Tribute monster |
| `oncePerTurn` | usable once per turn: counted per player and card name |
<!-- block-table:end -->

## Adding a card and trying it

1. Add the entry to `Assets/Cards/Data/cards.json` with a new `image_code` and a new `name`.
2. Optional picture: `Assets/Cards/Art/<image_code>.jpg`. Without one the card shows a plain placeholder in its attribute colour.
3. In the Unity Editor run **DuelChaos > Build Card Library** (it copies the card data and pictures into the library the builds read).
4. Run **DuelChaos > Card Lab** (or choose the Card Lab on the main menu). Click an empty zone, or a player's Deck, to put your card there; the PLAY EFFECT buttons summon, attack, flip or chain so you can watch it work. CLEAR empties the table, DRAW 5 fills the hand.
5. Put it in a deck with the deck builder and play a duel against yourself (hot-seat).
6. Write a test: one scenario per card in `Assets/Tests/EditMode/Cards/SampleCardScenarioTests.cs`, run with `dotnet test` in `Tools/EngineTests`.

**LAN and online play:** every player in a game needs the same card set. The LAN host checks every deck against its own card pool and refuses a deck with a card it does not know. Share the changed `cards.json` (and the pictures) with everybody, or ship a build.

## A new kind of effect needs code

When no block does what a card needs, add one in C#: a class that implements `IEffect` in `Assets/Scripts/Engine/Effects/`, and one line in `EffectRegistry.CreateBlock`. The engine is plain C# (no Unity), so the block is testable with `dotnet test`.

```csharp
// Both teams gain the same amount of Life Points. Setting: amount.
public class GainForEveryone : IEffect
{
    private readonly EffectSpec spec;
    public GainForEveryone(EffectSpec spec) { this.spec = spec; }

    public string CheckActivate(DuelEngine engine, Card card) => null;   // a reason text blocks the activation; null = allowed

    public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
    {
        foreach (var team in engine.Teams) engine.ChangeLifePoints(team, spec.amount);
        yield break;   // yield a Prompt to ask a player something and read the answer after it
    }
}
```

```csharp
case "GainForEveryone": return new GainForEveryone(spec);   // in EffectRegistry.CreateBlock
```

Then run `WriteBlockTable` so the table above lists it, and add a test. A lasting property instead of an action is a trait: one row in `EffectRegistry.Traits` plus a field on `Card` that the engine reads.
