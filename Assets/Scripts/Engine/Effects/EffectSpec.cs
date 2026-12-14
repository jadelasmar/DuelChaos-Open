using System;

namespace DuelChaos.Engine
{
    // The settings of one effect, as written in cards.json ("effects": [ { "block": "ChangeLife", "side": "you", ... } ]).
    // One flat class on purpose: Unity's JsonUtility (the JSON reader the project uses) can fill it, and every block just
    // reads the fields it needs. An empty string or 0 means "not set". Field names match the JSON.
    [Serializable]
    public class EffectSpec
    {
        public string block;        // which building block: "ChangeLife", "DestroyMonsters"... (see EffectRegistry)
        public string side;         // whose cards / life points: "you" (your team), "opponent" (the opposing team), "all" (everybody)
        public string mode;         // block-specific word: "gain" / "damage", "attack" / "defense" / "toggle", "return"...
        public int amount;          // life points, number of cards to draw, level of a trait...
        public int count;           // how many cards are chosen; 0 = all of them
        public int discard;         // cards to discard afterwards (Slate Crane)
        public string per;          // "monsterOnField": the amount is multiplied by the monsters on the field
        public string kind;         // "spell", "trap" or "any" (spell / trap blocks)
        public string name;         // a card name (search the Deck for it)
        public string monsterType;  // only monsters of this type ("Fiend")
        public bool faceUp;         // only face-up cards
        public bool lowestAtk;      // only the monsters with the lowest ATK
        public bool flipCheck;      // flip the chosen card face-up first, and only destroy it if it is the right kind
        public bool damageBoth;     // after destroying: both teams take damage equal to the destroyed monster's ATK
        public string requiresName; // can only be activated while you control a face-up monster with this name

        // The cost of the activation (paid before it is declared, kept paid when the card is negated). Written on the first effect of the card.
        public int costLife;        // pay this many life points
        public int costDiscard;     // discard this many OTHER cards from your hand
        public int costTribute;     // offer this many of your monsters as a Tribute
        public bool costHalfLife;   // pay half of your team's life points (Azure Harrier)
        public bool costTributeSelf; // offer THIS card as a Tribute (Silver Mantle): it must be face-up on the field
        public bool onlyFoeTurn;     // the effect can only be used while it is the turn of a player of the other team (Silver Mantle)

        // Triggered effects, equips and stat bonuses (batch J1). A setting with "trigger" is not activated: it starts by itself when the event happens.
        public string window;       // "directDamage", "attackDeclared"...: the card is activated by the player, but only in this window (see WindowKind)
        public bool alsoInChain;    // a card with a window that may also answer a link of a chain (Azure Harrier)
        public string windowSeat;   // "own" = only for the TEAM the event belongs to (you and your teammate), "foe" = only for the other team, empty = any seat
        public int turns;           // the card stays on the field for this many of the opponent's turns (Thorn Totem: 3)
        public string trigger;      // "flip", "sentByBattle", "yourStandby", "ownStandby", "youDraw", "directDamage" (see TriggerEvent)
        public int atk;             // ATK bonus (blocks "StatPassive" and "Equip")
        public int def;             // DEF bonus
        public int atkPerCounter;   // ATK added for every Counter on the card (Mossy Totem: -200)
        public string attribute;    // only monsters of this attribute ("WATER")
        public string exceptType;   // NOT monsters of this type (Jade Totem: "Machine")
        public string monsterTypes; // only monsters of one of these types, written "Dinosaur|Zombie|Rock" (a type-limited field aura)
        public bool fromHand;       // a Special Summon procedure that may also use monsters in the hand (Valkyrion)
        public string mode2;        // a second block-specific word ("ifFlipped"; for an Equip Card the Type it makes the monster, "Dragon")        // a second block-specific word ("ifFlipped")
        public bool onlyDefensePosition;   // a trigger that works only while the monster is face-up in Defense Position (Crimson Warden)
        public bool onlySelf;       // a trigger of "damageInflicted" that counts only when this very card inflicted the damage
        public bool faceDown;       // only face-down cards (Ember Golem)
        public int maxDef;          // only monsters with this DEF or less (Frost Badger)
        public bool onlyAttackPosition;   // a trigger that works only while the monster is face-up in Attack Position (Gilded Totem)
        public int maxAtk;          // only monsters with this ATK or less
        public int level;           // only monsters of this Level (Amber Lantern: 4)
        public string position;     // "attack": the monster is summoned face-up in Attack Position without asking; in an aura: only monsters in this position ("defense")
        public bool sameName;       // an aura that only works for monsters that share their name with another monster on the field (Gilded Lantern)
        public bool destroyAtEnd;   // the monsters this card changed are destroyed in the End Phase (Ivory Sprite)
        public bool optional;       // "you may": the player can choose not to do it

        public bool levelFromCost;  // the monster must have the level of the Tribute monster (plus levelOffset)
        public int levelOffset;
        public bool oncePerTurn;     // usable once per turn: counted per player and card name (Seat.EffectUsedOnTurn)
    }
}
