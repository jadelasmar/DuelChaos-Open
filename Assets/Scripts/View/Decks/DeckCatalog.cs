using System;
using System.Collections.Generic;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // The card pool a deck may draw from: every card that is in the game.
    public static class DeckCatalog
    {
        private static Dictionary<string, string> pool;
        private static List<CardData> poolCards;

        // Every card a deck may use (the in-game cards), in the order of cards.json.
        public static IReadOnlyList<CardData> Pool { get { Build(); return poolCards; } }

        // The name of a card that is in the game (CardFactory.IsInGame), null for any other code.
        public static string NameOf(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            Build();
            return pool.TryGetValue(code, out string name) ? name : null;
        }

        // A Fusion Monster belongs in the extra deck (cards.json: stats.monster_kind "Fusion"); every other card, and any unknown code, in the main deck.
        public static bool IsExtra(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            Build();
            return extra.Contains(code);
        }

        private static HashSet<string> extra;
        private static Dictionary<string, CardData> byCode;

        // The card data of a card in the game, null for any other code.
        public static CardData DataOf(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            Build();
            return byCode.TryGetValue(code, out var data) ? data : null;
        }

        private static void Build()
        {
            if (pool != null) return;
            OpenTiming.Mark("beforeCatalog");
            pool = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            poolCards = new List<CardData>();
            extra = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            byCode = new Dictionary<string, CardData>(StringComparer.OrdinalIgnoreCase);
            foreach (var data in CardDatabase.All)
                if (CardFactory.IsInGame(CardFactory.FromData(data)))
                {
                    pool[data.image_code] = data.name;
                    poolCards.Add(data);
                    byCode[data.image_code] = data;
                    if (data.stats != null && data.stats.monster_kind == "Fusion") extra.Add(data.image_code);
                }
            OpenTiming.Mark("catalogBuild");
        }

        // Empty = the deck can be played. A deck with problems can still be saved as a draft but never starts a duel.
        public static List<DeckProblem> Problems(SavedDeck deck) => DeckValidator.Validate(deck.main, deck.extra, NameOf);

        // A saved, editable copy of any deck (the way to change a built-in one). Null with the reason in error when it could not be saved.
        public static SavedDeck Duplicate(SavedDeck source, DeckStore store, out string error)
        {
            string suffix = " copy";
            string name = source.name.Length + suffix.Length > DeckStore.MaxNameLength ? source.name.Substring(0, DeckStore.MaxNameLength - suffix.Length) : source.name;
            var copy = new SavedDeck { id = DeckStore.NewId(), name = name + suffix, main = new List<string>(source.main), extra = new List<string>(source.extra) };
            error = store.Save(copy);
            return error.Length == 0 ? copy : null;
        }
    }
}
