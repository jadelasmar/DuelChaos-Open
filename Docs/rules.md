# Rules

How a duel of this game works, as the engine (`Assets/Scripts/Engine`) plays it. The engine is the reference: when this page and the code disagree, the tests decide and this page is fixed.

## The duel

- Two teams. In **1v1** each team is one player with **8,000 Life Points**. In **2v2** each team is two players who share **one pool of 16,000 Life Points**.
- A team loses when its Life Points reach 0, when one of its players must draw from an empty Deck, or when it surrenders.
- Each player has a **Deck** of 40 to 60 cards and an **Extra Deck** of up to 15 Fusion Monsters. At most 3 copies of a card, counted over both.
- Each player starts with 5 cards. The first player of the duel does not draw on the first turn.

## The table

Each player has 5 Monster Zones, 5 Spell and Trap Zones, a Field Zone, a Deck, an Extra Deck, a Graveyard and a Banished pile. In 2v2 the team's two players sit side by side; each has their own zones.

## A turn

1. **Draw Phase**: draw 1 card.
2. **Standby Phase**: effects that happen "in the Standby Phase" run.
3. **Main Phase 1**: summon, set and activate cards.
4. **Battle Phase**: attack. There is no Battle Phase on the first turn of a 1v1 duel; in 2v2 nobody attacks before the fourth turn, so every player has had one turn first.
5. **Main Phase 2**: like Main Phase 1.
6. **End Phase**: effects that end "at the end of the turn" stop; a player with more than 6 cards in hand discards down to 6.

## Monsters

- Once per turn a player may **Normal Summon** (face-up in Attack Position) or **Set** (face-down in Defense Position) one monster from the hand.
- A monster of Level 5 or 6 needs **1 Tribute**, Level 7 or more needs **2**: monsters of yours sent to the Graveyard to make room. In 2v2 your teammate's monsters may be Tributes too, if your teammate agrees to each one.
- A face-down monster can be **Flip Summoned** to face-up Attack Position. Flipping it face-up starts its FLIP effect.
- Once per turn a monster may change between Attack and Defense Position, but not on the turn it came to the field.
- **Special Summons** come from card effects, Fusion Summons included. A Fusion Monster comes from the Extra Deck when a fusion Spell sends the materials it lists to the Graveyard.

## Battle

- Each monster in Attack Position may attack once per Battle Phase.
- Attacking a monster in Attack Position: the lower ATK is destroyed and its controller takes the difference as damage; equal ATK destroys both, with no damage.
- Attacking a monster in Defense Position: if ATK is higher than DEF the defender is destroyed (no damage unless the attacker pierces); if lower, the attacker's controller takes the difference and nothing is destroyed. A face-down defender is turned face-up first.
- A **direct attack** is allowed only when the opposing team has no monster at all. In 2v2 that means neither opponent has a monster. The damage goes to the opposing team's pool.

## Spells, Traps and chains

- A Spell is activated from the hand or from a Set card during its owner's Main Phase. A Quick-Play Spell may also answer, like a Trap, but only on your own turn from the hand, and not on the turn it was Set.
- A Trap must be Set first and may be activated from the next turn on, also during the opponent's turn.
- Some cards can only be activated at one moment (their **window**: "when an opponent attacks", "when a monster is summoned", ...).
- When a card is activated, the other side may answer with a card that is fast enough. Answers form a **chain** that resolves from the last link back to the first. A Counter Trap answers anything; only another Counter Trap answers it.
- In 2v2 the other team answers first, with one question for both of its players, then the acting player's teammate.
- Continuous Spells and Traps and Equip Spells stay on the field. An Equip Spell goes to the Graveyard with its monster.
- One **Field Spell** per team: a new one replaces the team's old one, whichever teammate played it.

## Hidden information

- Your hand, your face-down cards and the order of your Deck are hidden from the other team.
- In 2v2 teammates see each other's hands.
- A card can make a hand shown to another team for as long as it stays face-up, or show one player one card for a moment. Nobody else learns which card that was.

## 2v2

- Turn order: player A of team 1, player A of team 2, player B of team 1, player B of team 2, and around again.
- "You" on a card means your team: your Life Points are the team's pool, "your Graveyard" is both teammates' Graveyards, "a monster you control" can be your teammate's.
- An effect on a hand, a Deck or a Graveyard of an opponent picks **one** opponent; when only one opponent fits, nobody is asked.
- A Fusion Summon may use materials from your hand and from your whole team's side of the field; the Fusion Monster comes from your own Extra Deck.
