namespace DuelChaos.Engine
{
    // One ATK / DEF change that a Field Spell gives to every monster that fits it, on both sides of the field (Crimson Wisp: WATER +500 / -400; Iron Badger has two of
    // them: Fiend and Spellcaster +200, Fairy -200). Built from the "FieldAura" settings of the card (EffectRegistry), read by DuelEngine.AuraChange.
    public class Aura
    {
        public IStatBonus Bonus;
        public bool OnlyIfFlipped;  // the aura works only after the monster has been flipped 
        public string Side;        // "self": only the monster the aura belongs to; "opponent": only monsters of the other team (Amber Totem)
        public string Condition;   // "ownBattle" / "foeBattle": only during the Battle Phase of the card's own team / of the other team
        public string Position;    // "defense" / "attack": only monsters in this battle position (Quiet Warden)
        public bool SameName;      // only a monster that has another monster of the same name on the field (Gilded Lantern)
        public string Attribute;   // "WATER": only monsters of this attribute (empty = every monster)
        public string[] Types;     // only monsters of one of these types (a type-limited field aura: "Dinosaur|Zombie|Rock" in cards.json, split once when the card is built,
                                   // because DuelEngine.AuraChange runs every frame and must not allocate); null = no type filter
    }
}
