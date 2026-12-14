using System;
using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // One physical card in a duel: a monster, or a spell with an effect.
    // Later the Unity side will build these from CardDefinition ScriptableObjects,
    // so the engine itself never needs UnityEngine.
    public class Card
    {
        // --- Printed data (never changes) ---
        public string Name { get; }
        public CardKind Kind { get; }
        public IEffect Effect { get; set; }   // what happens when it is activated (a spell / trap, or the ignition effect of a monster); null = no effect
        public int Level { get; }
        // The ATK / DEF used in battle: the printed number plus everything that changes it (never below 0).
        // "internal set": only the constructor and DuelEngine.DebugSetStats (the Card Lab) change the printed numbers.
        // Night Harrier: during the turn it was swapped, the original ATK is the DEF and the other way round (everything else is added to the new numbers).
        // A shadow of a duel (ShadowDuel, a client that does not run the rules) cannot work out auras and Equip Cards: it holds the numbers the server told it (-1 = none, work it out).
        internal int FactAttack = -1, FactDefense = -1;
        internal bool? FactNegated;
        public int Attack { get => FactAttack >= 0 ? FactAttack : Math.Max(0, (StatsAreSwapped ? BaseDefense : BaseAttack) + StatChange(true)); internal set => printedAttack = value; }
        public int Defense { get => FactDefense >= 0 ? FactDefense : Math.Max(0, (StatsAreSwapped ? BaseAttack : BaseDefense) + StatChange(false)); internal set => printedDefense = value; }
        private int BaseAttack => printedAttack;
        private int BaseDefense => printedDefense;
        private int printedAttack, printedDefense;
        private bool StatsAreSwapped => StatsSwappedOnTurn != 0 && Engine != null && Engine.TurnNumber == StatsSwappedOnTurn;
        public int PrintedAttack => printedAttack;     // the number printed on the card: the view colours ATK / DEF that differ from it
        public int PrintedDefense => printedDefense;
        public IStatBonus SelfBonus { get; set; }   // a bonus the monster gives itself while face-up on the field (Iron Beacon)
        public WindowKind? ActivationWindow { get; set; }   // a card that can ONLY be activated in this window (Frost Harrier: right after your monster inflicted direct damage)
        public string WindowSeat { get; set; }               // whose window: "own" (the team the event happened to: you and your teammate), "foe" (the other team), anything else = any seat
        // A lasting rule of a face-up card (trait "LastingRule", setting mode = the rule's name): Amber Badger, Cobalt Totem, Amber Sprite, Toll, Ivory Golem,
        // Mossy Herald, Cobalt Crane... The engine looks for the card by name (DuelEngine.RuleCard) at the place where the rule matters.
        public string RuleName { get; set; }
        public string RuleType { get; set; }     // the monster Type the rule is about ("Insect", "Dragon")
        public int RuleAmount { get; set; }      // a number the rule needs (Toll: 500, Cobalt Crane: Level 2)
        internal int SentByFoeTurn;                         // the turn in which an opponent's card effect sent this Spell Card to the Graveyard (Brass Crane)
        public bool NoDirectAttack { get; set; }            // Lunar Badger: cannot attack a player directly
        public bool LocksAttackerNextTurn { get; set; }     // Willow Herald: a monster attacking it cannot attack in its following turn ...
        public string LocksAttackerExceptType { get; set; } // ... unless it is of this Type (Zombie)
        internal int NoAttackTurn;                          // the turn in which this monster cannot attack (Willow Herald's mark)
        public bool ReturnsAttacker { get; set; }           // Brass Badger: the monster that attacks it returns to its owner's hand
        public bool BanishesInBattle { get; set; }          // Lunar Herald: it and the monster it battles are removed from play
        public BattleBonusRule BattleBonus { get; set; }    // Pale Sprite, Copper Sprite: a bonus during damage calculation against a Type or Attribute; null = none
        internal List<(Card monster, int lost, int stamp)> HalvedMonsters;   // Ember Beacon: the attackers it halved, the ATK each lost and its field stamp then (given back when it leaves the field)
        public bool AddsHalfTargetAtk { get; internal set; }// Amber Beacon: when the equipped monster attacks a monster, its ATK grows by half of that monster's ATK for the battle
        public bool IsFusionMonster { get; set; }           // a Fusion Monster: it lives in the Fusion Deck (Seat.ExtraDeck) and comes out by a Fusion Summon
        public bool IsRitualMonster { get; set; }           // a Ritual Monster: it comes out of the hand by its Ritual Spell
        public string RevealMode { get; set; }              // "bell" / "eye" / "respect": while face-up, a hand is shown (DuelEngine.Reveal.cs: Night Warden, Ivory Totem, Umber Keeper)
        public bool IsFusionSubstitute { get; set; }        // stands in for any one fusion material (Thorn Lantern...)
        public string[] FusionMaterials { get; set; }       // the names of the materials of a Fusion Monster, from its first text line
        public bool UsedAsFusionMaterial { get; internal set; }   // it was sent to the Graveyard as a material of a Fusion Summon (Supply)
        public SummonProcedure Procedure { get; set; }      // "can only be Special Summoned by ...": the way to summon it from the hand (Quiet Crane, the Spirits, the Moths...)
        public string SummonOnlyBy { get; set; }            // it comes to the field only through one named Spell (Night Golem)
        public bool CannotBePlayedNormally => Procedure != null || SummonOnlyBy != null;   // no Normal Summon, no Set
        public bool AttackNeedsTribute { get; set; }        // Ashen Keeper: it can attack only if you offer another monster of yours as a Tribute
        public int AttackCostLife { get; set; }             // Ivory Warden: this much of the team's Life Points must be paid to attack with it
        public bool PiercesSelf { get; set; }               // Copper Mantle: the difference is battle damage when it attacks a lower Defense Position monster
        public bool ReturnsToHandAtEnd { get; set; }        // Hollow Wisp: back to the hand at the end of its controller's turn
        public bool SpecialSummoned { get; internal set; }  // it came to the field by a Special Summon (Lunar Sprite)
        internal int DiedInBattleTurn;                      // the turn in which this monster was sent to the Graveyard as a result of battle (Umber Sprite...)
        public bool SummonWasFlip { get; internal set; }    // the last summon of this monster was a Flip Summon (Ashen Warden is only destroyed by a Normal Summon)
        public bool WasFlipped { get; internal set; }       // Brass Wisp: it has been turned face-up (by a FLIP) at least once
        public bool IsHat { get; internal set; }            // Iron Mantle: a Spell / Trap Card from the Deck that stands in a Monster Zone as a 0/0 monster until the end of the Battle Phase
        internal int BorrowedOnTurn;                        // Cinder Golem: the turn in which this Spell Card was taken from a Graveyard into a hand (0 = not borrowed)
        public string EquipMonsterType { get; internal set; }   // an Equip Card that only fits one Type (Stone Warden checks it when it moves the card)
        public string UnaffectedBySpellsWith { get; set; }   // Hollow Herald, Copper Wisp: no Spell Card affects it while a face-up Field Spell of this name (Cobalt Wisp) is on the field
        public string ShieldedTypeFromTargets { get; set; }   // Slate Sprite: while face-up, no Spell, Trap or effect can pick a face-up monster of this Type (Dragon) as its target
        public string UnattackableWith { get; set; }        // Copper Wisp: the opponent's monsters cannot attack it while a face-up Field Spell of this name is on the field
        public bool NegatesFlipEffects { get; set; }        // Slate Keeper: while face-up, FLIP effects are negated
        public bool BlocksOpponentAttacks { get; set; }     // Thorn Totem: while face-up, the opponent's monsters can not attack
        public int TurnsLeft { get; internal set; }         // a card that stays for a number of its controller's own Standby Phases (Thorn Totem: 3; Jad, 2026-11-18)
        internal int TempAtk;                               // an ATK bonus until the end of the turn (a boost card)
        internal int TempDef;                               // a DEF change until the end of the turn (Jade Warden)
        internal int LongAtk, LongDef;                      // a change that lasts until the End Phase of turn LongBonusEnds (Bazoo: the opponent's next turn; Rust Harrier)
        internal int LongBonusEnds;
        internal int UsedOnTurn;                            // the turn its "once per turn" effect was last used (Ivory Crane, Quiet Lantern)
        internal int PositionLockedUntil;                   // its position can not be changed up to this turn (Azure Crane: its controller's next turn)
        internal int DestroyAtEndOfTurn;                    // destroyed in the End Phase of this turn (Night Sprite)
        internal bool EquipPreventsAttack;                  // an Equip Card: the equipped monster cannot attack (Velvet Herald)
        internal bool ReturnsToHandAtDoom;                  // an Equip Card: it goes back to its owner's hand when the monster it marked is destroyed (Velvet Herald)
        // Destroyed by battle but still on the field until the Damage Step ends (its FLIP effect resolves first; rulebook: Damage Step moments 4 and 5).
        // It is not a monster any more for every effect (Seat.Monsters skips it), so nothing can choose it.
        public bool DestroyedByBattle;
        internal int AnnouncedAttack = -1, AnnouncedDefense = -1;   // the ATK / DEF the screen was last told about (-1 = not on the field); see DuelEngine.AnnounceStatChanges
        internal Position LastPosition;                     // how it lay on the field, and who controlled it, when it left the field (Lunar Wisp)
        internal Seat LastController;
        public int DoomsAttackerTurns { get; set; }         // Jade Totem: a monster attacking it is destroyed at the End Phase of its controller's 2nd turn after the attack
        public string DoomSparesType { get; set; }          // ...unless it is of this type ("Machine")
        public int DismissesUpToLevel { get; set; }         // Slate Golem: while face-up, monsters of this level or lower that were Normal / Flip Summoned this turn are destroyed in the End Phase
        internal int FieldStamp;                            // a number that grows each time a card arrives on the field (see DuelEngine.MoveCard)
        internal int SummonedOnTurn;                        // Normal Summoned (face-up) or Flip Summoned on this turn (not Set, not Special Summoned): Slate Golem
        public DoomMark Doom { get; internal set; }         // attacked a Jade Totem (or equipped with Velvet Herald): the countdown to its destruction; null = not marked
        public bool IsDoomed => Doom != null && Doom.TurnsLeft > 0;
        public bool DestroysEquips { get; set; }    // an Equip Card put on this monster is destroyed at once
        public bool HasFlipEffect { get; set; }     // the card text starts with "FLIP:" (Willow Beacon asks)
        public bool ReusableEffect { get; set; }             // Stone Harrier, Azure Wisp: while face-up, the effect of this Continuous Trap may be activated again
        public string DirectAttackAttributes { get; set; }   // Cinder Lantern: may attack directly if the opponents' only face-up monsters have these Attributes ("EARTH|WATER|FIRE")
        internal bool ReturnControlAtEnd;           // taken "until the end of the turn" (Opal Warden): goes back to its owner in the End Phase
        internal int ReturnControlOnTurn;           // taken "until your next End Phase" (Cobalt Herald): goes back in the End Phase of this turn
        public bool IsFieldSpell { get; set; }      // a Field Spell: goes in the Field Zone, not in a Spell & Trap Zone
        public List<Aura> Auras { get; } = new List<Aura>();   // a Field Spell: the ATK / DEF changes it gives to every monster that fits, on both sides (Crimson Wisp has one, Iron Badger two)
        public bool ForcesFaceUp { get; set; }      // Crimson Sprite: while face-up, no card can be Set or turned face-down; it is played face-up instead
        public bool BlocksTributes { get; set; }    // Velvet Mantle: while face-up, nobody can offer a monster as a Tribute
        public int BlocksAttackersWithAtk { get; set; }   // Slate Mantle: while face-up, monsters with this ATK or more can not attack (both sides); 0 = off
        internal DuelEngine Engine;                 // the duel the card plays in (set by the DuelEngine constructor): auras need to look at the other fields
        public bool Continuous { get; set; }        // a Continuous Spell / Trap: it stays face-up on the field after its activation
        public List<CardTrigger> Triggers { get; } = new List<CardTrigger>();   // "when X happens, do Y" effects
        public EffectStatus EffectStatus { get; set; }   // does it play with its real effect? (set by the factory)
        private string monsterType, attribute;
        public string MonsterType { get => TypeOverride ?? monsterType; set => monsterType = value; }   // "Fiend", "Dragon"...; set by the factory, used by effect filters
        public string Attribute { get => AttributeOverride ?? attribute; set => attribute = value; }   // "DARK", "FIRE"...
        public string TypeOverride { get; internal set; }        // an Equip Card makes the monster another Type (Pale Herald: Dragon)
        public string AttributeOverride { get; internal set; }   // ... or another Attribute (Dusk Harrier)
        internal Card OverrideSource;                            // the Equip Card that did it: when it leaves, the override ends
        public bool AttractsAttacks { get; internal set; }
        internal bool EquipDrawsAttacks => AttractsFromEquip;
        public bool AttractsFromEquip { get; internal set; }       // Azure Keeper: the opponent's monsters must attack this monster if they attack
        internal Seat PreviousController;                        // the player who controlled the monster before its control changed (Dusk Lantern, Frost Golem)
        public bool IsSpellCard => Kind == CardKind.Spell || Kind == CardKind.QuickSpell;
        public bool IsTrapCard => Kind == CardKind.Trap || Kind == CardKind.CounterTrap;
        // Hollow Sprite negates Trap Cards, Crimson Golem Spell Cards (DuelEngine.NegatorOf). A plain loop inside: the screen asks for ATK / DEF every frame.
        public bool EffectIsNegated => FactNegated ?? (Engine != null && Engine.EffectNegated(this));
        public bool IsToken { get; set; }   // a token is made during the duel and just disappears when it leaves the field (none exist yet)
        public bool CanAttackDirectly { get; set; }   // card text: "may attack your opponent's Life Points directly"
        public bool IsEffectMonster { get; set; }     // the data says "Effect": a card that counts Effect Monsters reads it
        public bool DefenseAfterAttack { get; set; }  // Azure Crane: after it attacks it is changed to Defense Position at the end of the Battle Phase
        public string BattleKillType { get; set; }   // Stone Totem: a monster of this Type that battles the equipped monster is destroyed at the end of the Battle Phase
        internal List<KeyValuePair<Seat, int>> BlockedZones;   // Gilded Golem: the Monster Zones it selected
        public bool QuickEffect { get; set; }        // a monster whose effect is a Quick effect (Spell Speed 2): face-up on the field it may answer a chain link (Silver Mantle)
        internal int TokensOwed;                     // Cinder Sprite: tokens she may place at the end of her controller's turn (one per monster she destroyed in battle)
        public bool CannotBeNegated { get; set; }    // Unnegatable card: no card can negate its activation or its effect
        public bool AlsoInChain { get; set; }         // a card with a window that may also answer a link of a chain (Azure Harrier)
        public bool NegatesTraps { get; set; }            // Hollow Sprite: while face-up, Trap Cards cannot be activated and face-up Traps have no effect
        public bool NegatesSpells { get; set; }           // Crimson Golem: while face-up, the effects of all Spell Cards are negated
        public bool BlocksAllAttacks { get; set; }        // Umber Beacon: while face-up, no monster can attack (both sides)
        public int BlocksAttackersOfLevel { get; set; }   // Dusk Golem: while face-up, monsters of this Level or higher can not attack (both sides); 0 = off
        internal bool ReturnsControlOnLeave;              // Willow Harrier: when this Equip Card leaves the field, the monster goes back to its owner
        internal Card LinkedMonster;                      // Ember Warden / Hollow Keeper: the monster this card summoned (destroyed with the card)...
        internal Card LinkedCard;                         // ...and the card that summoned this monster (destroyed with the monster)
        internal bool GivesPiercing;                      // an Equip Card: its monster's attack on a Defense Position monster inflicts the difference as damage (Cinder Crane)
        internal int StatsSwappedOnTurn;                  // Night Harrier: in this turn the original ATK and DEF of the monster are swapped
        public Card LockedBy { get; internal set; }       // Dusk Totem: this monster can not attack or change position while that card is face-up on the field
        internal Card LockedMonster;                      // ...and the monster that card has selected
        internal Seat ChosenSeat;                         // Crimson Keeper: the opponent whose hand it hits (chosen when it was activated)
        public int AttacksPerTurn { get; set; } = 1;  // 2 = it may attack two times in one Battle Phase
        public string Code { get; set; }   // the id of the card in the card database ("TC001"); null for the placeholder cards.
                                           // The engine only carries it: names, pictures and text are the view's business.

        // Level 5-6 needs 1 tribute, level 7+ needs 2 (classic convention).
        // Chain speed: a response must be at least as fast as the link it answers.
        public int Speed =>
            Kind == CardKind.CounterTrap ? 3
            : Kind == CardKind.QuickSpell || Kind == CardKind.Trap || (Kind == CardKind.Monster && QuickEffect) ? 2
            : 1;

        public int TributesNeeded => FreeSummonWhenOutnumbered && Engine != null && Seat != null && Engine.OutnumberedBy(Seat) >= 2 ? 0 : Level >= 7 ? 2 : Level >= 5 ? 1 : 0;
        public bool FreeSummonWhenOutnumbered { get; set; }   // Slate Totem: no Tribute when the opponents have 2 or more monsters than you
        public bool AttacksFromDefense { get; set; }          // Silver Wisp: it can attack without being shifted to Attack Position

        // --- Duel state (only the engine changes these, hence "internal set") ---
        // The seat that CONTROLS the card: its field and, off the field, its owner. A monster taken with Opal Warden stands on the other
        // seat's field but still belongs to its Owner: it goes to the Owner's Graveyard, hand or Deck when it leaves the field [RB p.53].
        private Seat seat;
        public Seat Seat { get => seat; internal set { seat = value; if (Owner == null) Owner = value; } }
        public Seat Owner { get; private set; }
        public Zone Zone { get; internal set; }
        public Position Position { get; internal set; }   // spells/traps: FaceDownDefense = set, anything else = face-up
        public bool IsFaceUp => Position != Position.FaceDownDefense;

        // Turn numbers of the last time something happened; 0 = never (turns start at 1).
        // Storing the turn number means nothing has to be reset at the start of each turn.
        internal int TurnPlaced;
        internal int AtkShift, DefShift;   // lasting changes while on the field ("loses 500 ATK and DEF")
        internal int Counter;              // a small counter (Mossy Totem: Standby Phases that passed)
        internal int TriggerAmount;        // filled in right before a triggered effect resolves: the damage that triggered it...
        internal Card TriggerOther;        // ...or the other card (the monster that destroyed this one)
        internal Card EquippedTo;          // an Equip Card: the monster it is attached to
        internal IStatBonus EquipBonus;    // an Equip Card: what it gives that monster
        internal Func<List<Card>> EquipCandidates;   // an Equip Card: the monsters it could be put on now (Umber Totem moves it to another one)
        internal List<Card> Equips = new List<Card>();   // a monster: the Equip Cards attached to it
        public IReadOnlyList<Card> EquipCards => Equips;
        public Card EquippedMonster => EquippedTo;                                // read-only for the screen: the monster this Equip Card is attached to
        public int EquipAtk => EquipBonus != null && !EffectIsNegated ? EquipBonus.Atk(this) : 0;    // what this Equip Card gives right now
        public int EquipDef => EquipBonus != null && !EffectIsNegated ? EquipBonus.Def(this) : 0;
        internal int CostAtk;   // the ATK the offered monsters had on the field when they were offered (read in the Graveyard it would have lost its Equip and Field bonuses): Lunar Warden
        internal List<Card> CostCards = new List<Card>();   // the cards paid for the cost of the last activation (the Tribute / discard), read by the effect when it resolves
        internal int AttackedOnTurn;
        internal int AttacksThisTurn;   // how many attacks it made on AttackedOnTurn
        internal int PositionChangedOnTurn;

        // A monster. Example: new Card("Test Monster 1", level: 4, attack: 1500)
        public Card(string name, int level = 4, int attack = 1000, int defense = 1000)
        {
            Name = name;
            Kind = CardKind.Monster;
            Level = level;
            Attack = attack;
            Defense = defense;
        }

        // A spell or trap. Example: new Card("Test Trap E", new DamageOpponents(), CardKind.Trap)
        public Card(string name, IEffect effect, CardKind kind = CardKind.Spell)
        {
            Name = name;
            Kind = kind;
            Effect = effect;
        }

        // Everything that changes ATK (or DEF) of a monster on the field: lasting changes, its own bonus, its Equip Cards.
        private int StatChange(bool attack)
        {
            int total = attack ? AtkShift + TempAtk + LongAtk : DefShift + TempDef + LongDef;
            if (Zone != Zone.MonsterZone || !IsFaceUp) return total;
            if (Engine != null) total += Engine.AuraChange(this, attack);
            if (SelfBonus != null) total += attack ? SelfBonus.Atk(this) : SelfBonus.Def(this);
            foreach (var equip in Equips)
                if (equip.EquipBonus != null && !equip.EffectIsNegated && (Engine == null || !Engine.IsUnaffectedBy(this, equip))) total += attack ? equip.EquipBonus.Atk(equip) : equip.EquipBonus.Def(equip);
            return total;
        }

        public override string ToString() => Name;
    }
}
