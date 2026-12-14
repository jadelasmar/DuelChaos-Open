namespace DuelChaos.Engine
{
    // The moments that can start a card's triggered effect (see DuelEngine.Triggers.cs).
    public enum TriggerEvent
    {
        Flip,         // this monster was turned face-up (flip summon, attacked while face-down, flipped by an effect)
        SentByBattle, // this monster was sent from the field to the Graveyard as a result of battle
        YourStandby,  // the Standby Phase of the turn of this card's controller only, never of their teammate (Jad, 2026-10-25: Willow Warden is MY card, my teammate gets nothing); for an Equip Card: of the equipped monster's controller
        TeamStandby,  // the Standby Phase of the controller AND of their teammate (Ashen Crane only: it covers both fields, so both players pay; Jad, 2026-10-25)
        OwnStandby,   // only the Standby Phase of the controller's own turn: a loss that must not double in 2v2 (Mossy Totem's "its Standby Phases", Docs/rules.md)
        YouDraw,      // the controller of this card drew a card (or cards)
        DirectDamage, // a monster of the controller of this card (2v2: or of its teammate) inflicted damage with a direct attack
        SentToGraveyard, // this card was sent from the field to the Graveyard, whatever the cause (Pale Mantle)
        FoeAttacks,   // a monster of the OTHER team declared an attack (Ashen Crane)
        SentFromDeck, // this card was sent from its owner's Deck to the Graveyard by an effect of the OTHER team (Dusk Keeper)
        FoeEndPhase,     // the End Phase of a player of the OTHER team (Pale Crane)
        OwnHandDiscard,  // a card was discarded from the hand of the controller of this card (Lunar Crane)
        FoeDrawsOutside, // a player of the OTHER team drew outside of the Draw Phase (Appropriate)
        EquipFoeStandby, // the Standby Phase of a player of the team OPPOSING the owner of this Equip Card, whoever controls the equipped monster (Quiet Sprite, Cobalt Lantern)
        OwnEndPhase,     // the End Phase of the controller of this card, in his / her own turn (Jade Beacon)
        KilledInBattle,  // this monster destroyed a monster in battle (Lunar Badger): TriggerOther is the destroyed monster
        ControlChanged,  // control of this face-up monster was taken by another player (Dusk Lantern, Frost Golem)
        DiscardedByFoe,  // this card was discarded from its owner's hand by a card effect of the opponents (Azure Herald, Cinder Beacon)
        SummonedFromGraveyard, // a monster of the team was Special Summoned from a Graveyard (Hollow Warden)
        AnyStandby,      // every Standby Phase, whoever's it is (Cinder Warden)
        EquipOwnerStandby, // the Standby Phase of the player who controls this Equip Card, not of the equipped monster's controller (Willow Mantle)
        Attacks,         // this monster declares an attack (Jade Sprite)
        AnyNormalSummon, // any monster is Normal or Flip Summoned, whoever's it is (Lunar Beacon)
        GraveyardStandby,// the Standby Phase of the owner of this card while it lies in a Graveyard (Rust Mantle, Quiet Harrier)
        NormalSummoned,  // this monster was Normal Summoned or Flip Summoned (not Special Summoned): Umber Lantern, Opal Herald, Crimson Beacon, Ashen Warden...
        ChangedToAttack, // this monster was changed from face-up Defense to face-up Attack Position (Umber Warden)
        ChangedToDefense,// this monster was changed from face-up Attack to face-up Defense Position (Quiet Herald, Velvet Totem, Hollow Badger)
        LifeGained,      // the team of this card gained life points (Gilded Crane)
        VictimStandby,   // the Standby Phase of the player the card's monster was taken from, the monster's owner (Willow Harrier, Jad 2026-10-25: only that opponent, in their own Standby)
        FoeStandby,   // the Standby Phase of a player of the OTHER team (Willow Harrier, Copper Beacon; in 2v2 every opposing player's)
        FoeDiscard,   // a player of the OTHER team had a card discarded from the hand by a card effect (Gilded Mantle)
        AnyToGraveyard,  // any card was sent to the Graveyard, from anywhere (Silver Harrier); the card is the "other" card of the trigger
        FaceUp,          // this monster came onto the field face-up, or was turned face-up (Night Warden picks the opponent who shows their hand)
        DamageInflicted, // a monster of the controller's team inflicted battle damage (Crimson Keeper)
        SentToGraveyardFromAnywhere, // this card was sent to the Graveyard from anywhere: field, hand or Deck (Archfiend of Gilfer, Silver Totem, Rust Warden)
        Summoned,        // this monster was Normal, Flip or Special Summoned face-up ("If this card is Summoned")
        Destroyed        // this monster was destroyed on the field, by battle or by a card effect (Pale Warden)
    }

    // The moments in which a player may activate a card that waits for exactly this ("window" in cards.json). The engine opens the window, asks the seats that have
    // such a card, and runs the chain of the card they choose (DuelEngine.Windows.cs).
    public enum WindowKind
    {
        DirectDamage,      // your monster just inflicted direct damage (Frost Harrier)
        AttackDeclared,    // a monster declared an attack, before the Damage Step (Thorn Beacon, Hollow Mantle, a boost trap, Opal Totem)
        MonsterLeftField,  // a monster was sent from the field to the Graveyard (Brass Beacon)
        DestroyedInBattle, // a monster was destroyed by battle (Lunar Wisp)
        MonsterSet,        // a monster was Set face-down (Jade Harrier)
        Summoned,          // a monster was Normal, Flip or Special Summoned (Stone Wisp, Rust Wisp, Azure Harrier)
        HandDiscard,       // a card was discarded from the hand of a player of the team (Lunar Crane)
        DrawnOutside,      // a player drew a card outside of the Draw Phase (Appropriate)
        MonsterReturned,   // a monster of the team was returned from the field to the hand (Opal Mantle)
        EquipAttached,     // a monster was equipped with an Equip Card (Iron Lantern)
        DamageTaken,       // your team took damage (Jade Lantern, Cobalt Beacon)
        SpellDestroyed,    // a Spell Card of the team was destroyed by a card effect of the opponents (Gust)
        TrapDestroyed,     // a Trap Card of the team was destroyed by a card effect of the opponents (Stone Herald)
        PhaseStep          // after the draw, after the Standby effects, in the End Phase: any Trap / Quick-Play / Quick Effect, with a timer (Docs/rules.md 12.13)
    }

    // A triggered effect of a card: "when <event>, do <effect>". Built from the "trigger" setting in cards.json.
    public class CardTrigger
    {
        public TriggerEvent When { get; }
        public IEffect Effect { get; }
        public bool OnlyDefensePosition { get; set; }   // only while the card is a face-up monster in Defense Position (Crimson Warden)
        public bool OnlySelf { get; set; }             // a team event (damage inflicted) that counts only when THIS card was the one that did it (Cobalt Mantle)
        public bool OnlyAttackPosition { get; set; }   // only while the card is a face-up monster in Attack Position
        public bool OncePerTurn { get; set; }          // "only once per turn": per player and card name (none of the triggers needs it now; kept for the data)

        public CardTrigger(TriggerEvent when, IEffect effect)
        {
            When = when;
            Effect = effect;
        }

        // The words used in cards.json ("window": "attackDeclared"). null = unknown word.
        public static WindowKind? ParseWindow(string word)
        {
            switch (word)
            {
                case "directDamage": return WindowKind.DirectDamage;
                case "attackDeclared": return WindowKind.AttackDeclared;
                case "monsterLeftField": return WindowKind.MonsterLeftField;
                case "destroyedInBattle": return WindowKind.DestroyedInBattle;
                case "monsterSet": return WindowKind.MonsterSet;
                case "summoned": return WindowKind.Summoned;
                case "trapDestroyed": return WindowKind.TrapDestroyed;
                case "damageTaken": return WindowKind.DamageTaken;
                case "handDiscard": return WindowKind.HandDiscard;
                case "drawnOutside": return WindowKind.DrawnOutside;
                case "monsterReturned": return WindowKind.MonsterReturned;
                case "equipAttached": return WindowKind.EquipAttached;
                case "spellDestroyed": return WindowKind.SpellDestroyed;
                default: return null;
            }
        }

        // The words used in cards.json ("trigger": "flip"). null = unknown word.
        public static TriggerEvent? Parse(string word)
        {
            switch (word)
            {
                case "flip": return TriggerEvent.Flip;
                case "sentByBattle": return TriggerEvent.SentByBattle;
                case "yourStandby": return TriggerEvent.YourStandby;
                case "ownStandby": return TriggerEvent.OwnStandby;
                case "teamStandby": return TriggerEvent.TeamStandby;
                case "youDraw": return TriggerEvent.YouDraw;
                case "directDamage": return TriggerEvent.DirectDamage;
                case "sentToGraveyard": return TriggerEvent.SentToGraveyard;
                case "foeAttacks": return TriggerEvent.FoeAttacks;
                case "sentFromDeck": return TriggerEvent.SentFromDeck;
                case "foeStandby": return TriggerEvent.FoeStandby;
                case "faceUp": return TriggerEvent.FaceUp;
                case "victimStandby": return TriggerEvent.VictimStandby;
                case "normalSummoned": return TriggerEvent.NormalSummoned;
                case "attacks": return TriggerEvent.Attacks;
                case "controlChanged": return TriggerEvent.ControlChanged;
                case "killedInBattle": return TriggerEvent.KilledInBattle;
                case "ownEndPhase": return TriggerEvent.OwnEndPhase;
                case "ownHandDiscard": return TriggerEvent.OwnHandDiscard;
                case "foeDrawsOutside": return TriggerEvent.FoeDrawsOutside;
                case "equipFoeStandby": return TriggerEvent.EquipFoeStandby;
                case "foeEndPhase": return TriggerEvent.FoeEndPhase;
                case "discardedByFoe": return TriggerEvent.DiscardedByFoe;
                case "summonedFromGraveyard": return TriggerEvent.SummonedFromGraveyard;
                case "anyStandby": return TriggerEvent.AnyStandby;
                case "equipOwnerStandby": return TriggerEvent.EquipOwnerStandby;
                case "anyNormalSummon": return TriggerEvent.AnyNormalSummon;
                case "graveyardStandby": return TriggerEvent.GraveyardStandby;
                case "changedToAttack": return TriggerEvent.ChangedToAttack;
                case "changedToDefense": return TriggerEvent.ChangedToDefense;
                case "lifeGained": return TriggerEvent.LifeGained;
                case "foeDiscard": return TriggerEvent.FoeDiscard;
                case "anyToGraveyard": return TriggerEvent.AnyToGraveyard;
                case "damageInflicted": return TriggerEvent.DamageInflicted;
                case "sentToGraveyardAnywhere": return TriggerEvent.SentToGraveyardFromAnywhere;
                case "summoned": return TriggerEvent.Summoned;
                case "destroyed": return TriggerEvent.Destroyed;
                default: return null;
            }
        }
    }

    // An ATK / DEF bonus that depends on the game: "+300 for every card in your hand" (Iron Beacon), an Equip Card's bonus (Dusk Mantle).
    // "source" is the card the bonus belongs to (the monster itself, or the Equip Card).
    public interface IStatBonus
    {
        int Atk(Card source);
        int Def(Card source);
    }
}
