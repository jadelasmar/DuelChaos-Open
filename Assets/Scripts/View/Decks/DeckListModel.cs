using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // What the deck list screen shows and what its actions do: the player's decks (the server mirror) by name, one selected deck, and every action as a call that returns "" or the reason it did not happen in plain words. No Unity objects,
    // so a test drives it against a temp folder.
    public sealed class DeckListModel
    {
        private const string NewDeckName = "New deck", ImportedDeckName = "Imported deck";
        private const int MaxShownCodes = 3, MaxShownChars = 16;

        private readonly DeckStore store;
        private readonly List<SavedDeck> decks = new List<SavedDeck>();
        private readonly List<string> notices = new List<string>();
        private int selected;

        public DeckListModel(DeckStore store)
        {
            this.store = store;
            Reload(null);
            if (decks.Count == 0) NewDeck();   // a player with no deck on the device yet (a new account that holds only spare cards) still gets something to build in
        }

        public IReadOnlyList<SavedDeck> Decks => decks;
        public IReadOnlyList<string> Notices => notices;   // what the store could not load (corrupt files, decks of a newer version), kept for the whole visit
        public int Selected => selected;
        public SavedDeck Current => decks[selected];
        public int OwnCount => decks.Count;

        public void Select(int index)
        {
            if (index >= 0 && index < decks.Count) selected = index;
        }

        // Selects the deck with this id (nothing happens for an unknown id).
        public void SelectId(string id) => Select(decks.FindIndex(d => d.id == id));

        // DRAFT for a deck that breaks the deck rules (it cannot start a duel), READY for a deck that can be played.
        public static string Tag(SavedDeck deck) => DeckCatalog.Problems(deck).Count > 0 ? "DRAFT" : "READY";

        // The rule problems of a deck as plain sentences, at most `max` of them and then "and N more problems."
        public static List<string> ProblemLines(SavedDeck deck, int max = 4)
        {
            var problems = DeckCatalog.Problems(deck);
            var lines = problems.Take(max).Select(p => p.ToString()).ToList();
            if (problems.Count > max) lines.Add($"and {problems.Count - max} more problem{(problems.Count - max == 1 ? "" : "s")}.");
            return lines;
        }

        public string NewDeck() => SaveNew(UniqueName(NewDeckName), new List<string>(), new List<string>());

        public string DuplicateCurrent()
        {
            var copy = DeckCatalog.Duplicate(Current, store, out string error);
            if (copy == null) return error;
            Reload(copy.id);
            return "";
        }

        public string RenameCurrent(string name)
        {
            var deck = Current;
            var renamed = new SavedDeck { id = deck.id, name = name ?? "", main = deck.main, extra = deck.extra };
            string error = store.Save(renamed);   // the name is checked and trimmed there; the shown deck changes only when it is saved
            if (error.Length == 0) Reload(deck.id);
            return error;
        }

        public string DeleteCurrent()
        {
            var deck = Current;
            if (!store.Delete(deck.id)) return "The deck could not be deleted.";
            int at = selected;
            Reload(null);
            if (decks.Count == 0) return NewDeck();   // the builder always has a deck to show
            selected = Math.Min(at, decks.Count - 1);
            return "";
        }

        // Clipboard text in the deck list format. The cards must all be in the game; the deck rules are not checked (an imported deck may be a draft).
        public string Import(string text)
        {
            if (!DeckText.TryImport(text, out var parsed, out string error)) return error;
            var unknown = parsed.Main.Concat(parsed.Extra).Where(code => DeckCatalog.NameOf(code) == null).Select(Shown).Distinct().ToList();
            if (unknown.Count > 0)
            {
                string more = unknown.Count > MaxShownCodes ? $" and {unknown.Count - MaxShownCodes} more" : "";
                return "These cards are not in the game: " + string.Join(", ", unknown.Take(MaxShownCodes)) + more + ".";
            }
            return SaveNew(UniqueName(ImportedDeckName), parsed.Main, parsed.Extra);
        }

        public string ExportCurrent() => DeckText.Format(Current.main, Current.extra, DeckCatalog.NameOf);

        private static string Shown(string code) => code.Length > MaxShownChars ? code.Substring(0, MaxShownChars) : code;

        private string SaveNew(string name, List<string> main, List<string> extra)
        {
            var deck = new SavedDeck { id = DeckStore.NewId(), name = name, main = main, extra = extra };
            string error = store.Save(deck);
            if (error.Length == 0) Reload(deck.id);
            return error;
        }

        // "New deck", then "New deck 2", "New deck 3"...
        private string UniqueName(string baseName)
        {
            var taken = new HashSet<string>(decks.Select(d => d.name), StringComparer.OrdinalIgnoreCase);
            if (!taken.Contains(baseName)) return baseName;
            for (int n = 2; ; n++)
                if (!taken.Contains($"{baseName} {n}")) return $"{baseName} {n}";
        }

        // Reads the store again. selectId: the deck to select afterwards (the old selection index is kept when it is null).
        private void Reload(string selectId)
        {
            var own = store.LoadAll().OrderBy(d => d.name, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.id, StringComparer.Ordinal).ToList();
            foreach (string line in store.Report) if (!notices.Contains(line)) notices.Add(line);
            decks.Clear();
            decks.AddRange(own);
            int at = selectId == null ? -1 : decks.FindIndex(d => d.id == selectId);
            selected = at >= 0 ? at : Math.Min(selected, decks.Count - 1);
        }
    }
}
