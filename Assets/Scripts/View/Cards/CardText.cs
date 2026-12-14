using DuelChaos.Engine;

namespace DuelChaos.View
{
    // Printed text for the placeholder cards. When CardDefinition assets arrive (milestone 6)
    // the text will come from there instead.
    public static class CardText
    {
        // The real card's data, or null for the placeholder cards.
        public static CardData DataOf(Card card) => card.Code == null ? null : CardDatabase.Find(card.Code);

        public static string TypeLine(Card card) =>
            card.Kind == CardKind.Monster ? $"MONSTER · LEVEL {card.Level}"
            : card.Kind == CardKind.Trap || card.Kind == CardKind.CounterTrap ? "TRAP"
            : "SPELL";

        // The type line in the card viewer, e.g. "Monster / Normal". (Real types like "Dragon" come with the card design.)
        public static string ViewerType(Card card)
        {
            var data = DataOf(card);
            // e.g. "Warrior / Effect". The attribute is the icon in front of the line (Jad's phone test, 2026-11-17: with the word too the line was cut); the word
            // "DARK · Warrior / Effect" is only written when that icon is missing. A spell or trap has no attribute.
            if (data != null)
            {
                bool hasAttribute = card.Kind == CardKind.Monster && !string.IsNullOrEmpty(data.stats.attribute) && CardDatabase.GetIcon(AttributeIcon(card)) == null;
                return hasAttribute ? $"{data.stats.attribute.ToUpperInvariant()} · {data.stats.card_type}" : $"{data.stats.card_type}";
            }
            switch (card.Kind)
            {
                case CardKind.Monster: return card.Effect != null ? "Monster / Effect" : "Monster / Normal";
                case CardKind.QuickSpell: return "Spell · Quick";
                case CardKind.Trap: return "Trap · Normal";
                case CardKind.CounterTrap: return "Trap · Counter";
                default: return "Spell · Normal";
            }
        }

        // The type name in the top bar of the card face: "DRAGON", "WINGED BEAST"; "SPELL" / "TRAP" for the others.
        public static string FaceType(Card card)
        {
            if (EffectSides.IsTrap(card)) return "TRAP";
            if (card.Kind != CardKind.Monster) return "SPELL";
            var data = DataOf(card);
            return data != null && !string.IsNullOrEmpty(data.stats.monster_type) ? data.stats.monster_type.ToUpperInvariant() : "MONSTER";
        }

        // The icon names under Assets/Cards/Icons/ (CardDatabase.GetIcon). Spells and traps use the SPELL / TRAP "attribute".
        // null = no icon (a made-up test card without data, or a type with no picture).
        public static string AttributeIcon(Card card)
        {
            if (EffectSides.IsTrap(card)) return "Attributes/TRAP";
            if (card.Kind != CardKind.Monster) return "Attributes/SPELL";
            var attribute = DataOf(card)?.stats.attribute;
            return string.IsNullOrEmpty(attribute) ? null : "Attributes/" + attribute.ToUpperInvariant();
        }

        // The subtype picture of a spell or trap, drawn in the gem circle of its face (null = a monster). The Ritual Spell is the one subtype the engine has no flag for.
        public static string SubtypeIcon(Card card)
        {
            if (card.Kind == CardKind.Monster) return null;
            string name = card.Kind == CardKind.QuickSpell ? "Quick"
                : card.Kind == CardKind.CounterTrap ? "Counter"
                : card.IsFieldSpell ? "Field"
                : card.Effect is Equip ? "Equip"
                : card.Continuous ? "Continuous"
                : DataOf(card)?.stats.card_type == "Spell (Ritual)" ? "Ritual"
                : "Normal";
            return "Subtypes/" + name;
        }

        public static string TypeIcon(Card card)
        {
            var type = card.Kind == CardKind.Monster ? DataOf(card)?.stats.monster_type : null;
            return string.IsNullOrEmpty(type) ? null : "Types/" + type.Replace(' ', '_');   // "Winged Beast" -> Types/Winged_Beast.png
        }


        // The big plate at the bottom of a spell / trap face: "NORMAL SPELL", "QUICK SPELL", "COUNTER TRAP"...
        public static string PlateText(Card card) =>
            Subtype(card) + (card.Kind == CardKind.Trap || card.Kind == CardKind.CounterTrap ? " TRAP" : " SPELL");

        // Shown on the stat plate of spells and traps.
        public static string Subtype(Card card) =>
            card.Kind == CardKind.QuickSpell ? "QUICK"
            : card.Kind == CardKind.CounterTrap ? "COUNTER"
            : "NORMAL";

        public static string Body(Card card)
        {
            var data = DataOf(card);
            return data != null ? data.description : GenericBody(card);
        }

#if DEVTOOLS || UNITY_EDITOR
        // Dev only (the Card Lab): one line about the effect of a real card: built or not built. Never part of Body.
        public static string EffectLine(Card card)
        {
            switch (card.EffectStatus)
            {
                case EffectStatus.Real: return "REAL EFFECT: built.";
                case EffectStatus.NotBuilt: return "NOT BUILT: its effect is not built, so the card is not in the game.";
                default: return "";
            }
        }
#endif

        // What a card's effect class does, in words.
        public static string GenericBody(Card card)
        {
            switch (card.Effect)
            {
                case DestroyOneMonster _: return "Choose 1 monster on the field and destroy it.";
                case DrawThenMaybePay _: return "Draw 1 card. Then you may pay 1000 LP to draw 1 more.";
                case HealOrBurn _: return "Choose one: your team gains 1000 LP, or the opposing team takes 500 damage.";
                case SearchTopThree _: return "Look at the top 3 cards of your deck. Add 1 to your hand, send the rest to the graveyard.";
                case DamageOpponents _: return "The opposing team takes 300 damage.";
                case NegatePrevious _: return "Negate the chain link just below this one.";
                case DrawOne _: return "Draw 1 card.";
                case ReviveMonster _: return "Special summon 1 monster from your graveyard in attack or defense position.";
                case null: return "No effect.";
                default: return "";
            }
        }
    }
}
