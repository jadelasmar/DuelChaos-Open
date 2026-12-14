using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.View
{
    // One deck of the pick list: Valid = it can be played (DeckValidator); Note = what the row says under the name (the first problem for a deck that cannot).
    public sealed class PickEntry
    {
        public readonly SavedDeck Deck;
        public readonly bool Valid;
        public readonly string Note;
        public PickEntry(SavedDeck deck, bool valid, string note) { Deck = deck; Valid = valid; Note = note; }
    }

    // The decks a player may take into a LAN or online room: the player's own (the server mirror), by name, each with what the row says. Only a deck that
    // DeckValidator accepts can be chosen. Read from the store at each look, so a deck changed in the builder is found out.
    public sealed class DeckPickModel
    {
        private readonly List<PickEntry> entries = new List<PickEntry>();

        public DeckPickModel(DeckStore store)
        {
            foreach (var deck in store.LoadAll().OrderBy(d => d.name, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.id, StringComparer.Ordinal))
            {
                var problems = DeckCatalog.Problems(deck);
                entries.Add(new PickEntry(deck, problems.Count == 0, problems.Count == 0 ? NoteOf(deck) : problems[0].ToString()));
            }
        }

        public IReadOnlyList<PickEntry> Entries => entries;

        // The first deck that can be played (-1 = none): what a chair offers until its player picks another.
        public int FirstValid => entries.FindIndex(e => e.Valid);

        private static string NoteOf(SavedDeck deck) => $"{deck.main.Count} cards" + (deck.extra.Count > 0 ? $" + {deck.extra.Count} extra" : "");
    }
}
