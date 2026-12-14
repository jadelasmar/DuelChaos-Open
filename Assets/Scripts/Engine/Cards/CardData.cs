using System;

namespace DuelChaos.Engine
{
    // One card of Assets/Cards/Data/cards.json. The field names match the JSON, because the readers (Unity's JsonUtility, System.Text.Json in dotnet test)
    // fill fields by name.
    [Serializable]
    public class CardData
    {
        public string image_code;        // unique id such as "N01"
        public string image;             // Unity asset path of the card picture ("" = no picture)
        public string thumbnail;         // Unity asset path of the small picture ("" = no picture)
        public string name;
        public string description;
        public CardStats stats;
        public EffectSpec[] effects;     // the card's effect settings (Docs/making-cards.md); empty for a Normal monster
    }

    [Serializable]
    public class CardStats
    {
        public string category;      // "Monster", "Spell" or "Trap"
        public string card_type;     // "Warrior / Effect", "Spell (Quick-Play)", "Trap (Counter)"...
        public string attribute;     // monsters only
        public int level;            // monsters only (0 for spells and traps)
        public int atk;
        public int def;
        public string monster_kind;
        public string monster_type;
    }

    // The file as a whole: JsonUtility needs an object at the top, not a bare list.
    [Serializable]
    public class CardFile
    {
        public CardData[] cards;
    }
}
