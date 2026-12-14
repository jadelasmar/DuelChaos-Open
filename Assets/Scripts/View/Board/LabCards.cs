using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // The cards the Card Lab offers: every card of the pool, by name (the 16 Normal monsters cover the types and attributes tests need).
    public static class LabCards
    {
        // One card of the list, with what the picker needs to know to show it at the right places.
        public class Entry
        {
            public CardData Data;
            public bool Monster;
            public bool FieldSpell;   // goes to the Field Zone
        }

        // Every card of the pool, alphabetical, each name once.
        public static List<Entry> Build()
        {
            var entries = new List<Entry>();
            var listed = new HashSet<string>();
            foreach (var data in DeckCatalog.Pool.OrderBy(data => data.name, System.StringComparer.OrdinalIgnoreCase))
                if (listed.Add(data.name)) entries.Add(Make(data));
            return entries;
        }

        // The cards that fit a place of the board: monsters for a Monster Zone, Spells and Traps for a Spell & Trap Zone, Field Spells for the
        // Field Zone, and anything for a Deck (the hand, the Graveyard or the top of the Deck).
        public static bool Fits(Entry entry, ZoneKind kind)
        {
            switch (kind)
            {
                case ZoneKind.Monster: return entry.Monster;
                case ZoneKind.SpellTrap: return !entry.Monster && !entry.FieldSpell;
                case ZoneKind.Field: return entry.FieldSpell;
                default: return true;
            }
        }

        private static Entry Make(CardData data)
        {
            var sample = CardFactory.FromData(data);   // only to read what kind of card it is
            return new Entry { Data = data, Monster = sample.Kind == CardKind.Monster, FieldSpell = sample.IsFieldSpell };
        }
    }
}
