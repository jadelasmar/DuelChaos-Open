namespace DuelChaos.Engine
{
    // The phases of one turn, in order. DuelEngine.GoToPhase() moves through them.
    public enum Phase
    {
        Draw,
        Standby,
        Main1,
        Battle,
        Main2,
        End
    }

    // Where a card can be. Only the zones used so far are listed;
    // banished, extra deck etc. get added with the milestone that needs them.
    public enum Zone
    {
        Deck,
        Hand,
        MonsterZone,
        SpellTrapZone,
        Graveyard,
        Banished,  // removed from play: not in the Graveyard [RB p.54]
        FieldZone, // the Field Spell (one slot per seat; Docs/rules.md)
        ExtraDeck  // the Fusion Deck: Fusion Monsters wait here, face-down and apart from the Deck (Docs/rules.md). The screen shows moves from / to it as the Deck.
    }

    // Speed (who can respond to what) comes from the kind, see Card.Speed.
    public enum CardKind
    {
        Monster,
        Spell,        // speed 1: own Main Phase, empty chain only
        QuickSpell,   // speed 2
        Trap,         // speed 2, must be set first
        CounterTrap   // speed 3, must be set first
    }

    // Does a card play with its real effect? (Set by the factory; the card viewer and the Card Lab show it.)
    public enum EffectStatus
    {
        None,          // no effect to build (a plain monster)
        Real,          // its effect is built from the settings in cards.json
        NotBuilt       // a monster with an effect (or a fusion / ritual monster) that plays with its stats only for now
    }

    // Why a card moved. A view needs it: a spell that finished its effect simply goes to the Graveyard, a destroyed card breaks apart.
    public enum MoveCause
    {
        Other,       // anything not listed (draw, summon, discard, return to hand...)
        Destroyed,   // destroyed by battle or by an effect
        Resolved,    // a Spell / Trap that finished its effect goes to the Graveyard: this is NOT a destruction
        Tribute,     // offered as a Tribute
        Searched     // taken from a Deck into the hand by an effect (Cinder Harrier, the Noblemen): every player sees the card (Jad, 2026-11-18)
    }

    // How a monster sits on the field.
    public enum Position
    {
        FaceUpAttack,
        FaceUpDefense,
        FaceDownDefense
    }

    // How a monster was summoned. The window after a summon tells the cards: Stone Wisp answers only a Normal or Flip Summon.
    public enum SummonKind
    {
        Normal,
        Flip,
        Special
    }

    // Why the duel ended.
    public enum EndReason
    {
        LifePointsZero,
        DeckOut,
        Surrender
    }
}
