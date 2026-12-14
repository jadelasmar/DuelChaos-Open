using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // One line of the deck pane: all copies of a card name in one section. Code = the card the minus button removes.
    public readonly struct DeckRow
    {
        public readonly string Code, Name;
        public readonly int Count;
        public readonly bool IsExtra;
        public DeckRow(string code, string name, int count, bool isExtra) { Code = code; Name = name; Count = count; IsExtra = isExtra; }
    }

    // Editing one deck: add, remove, clear, rename, every change saved at once through the DeckStore.
    // CanAdd blocks only what DeckValidator can never allow (a fourth copy of a name, a 61st main card, a 16th extra card, a 76th card); the 40-card
    // minimum is not checked, so a draft can be built up from nothing. A Fusion Monster goes to the extra deck, every other card to the main deck:
    // cards.json marks them with stats.monster_kind "Fusion" (the same 34 cards that carry the FusionMonster effect block and a "/ Fusion" card_type).
    // No Unity objects, so a test drives it against a temp folder.
    public sealed class DeckEditModel
    {
        // The reasons are made once: the pool asks for one per visible row while it scrolls, and that makes no garbage.
        public static readonly string CopiesReason = $"{DeckValidator.MaxCopies} copies max",
            MainFullReason = $"Main deck full ({DeckValidator.MaxMain})", ExtraFullReason = $"Extra deck full ({DeckValidator.MaxExtra})",
            TotalFullReason = $"Deck full ({DeckValidator.MaxEntries})", UnknownReason = "This card is not in the game.";

        private readonly SavedDeck deck;
        private readonly DeckStore store;
        private readonly Func<string, string> nameOf;
        private readonly Func<string, bool> isExtra;
        private readonly List<DeckRow> rows = new List<DeckRow>();
        public const int MaxUndo = 50;   // the last 50 changes can be taken back
        private readonly List<(string[] main, string[] extra)> history = new List<(string[], string[])>();
        private readonly Dictionary<string, int> copies = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> byCode = new Dictionary<string, int>(StringComparer.Ordinal);   // copies of each exact code

        public DeckEditModel(SavedDeck deck, DeckStore store, Func<string, string> nameOf, Func<string, bool> isExtra)
        {
            this.deck = deck;
            this.store = store;
            this.nameOf = nameOf;
            this.isExtra = isExtra;
            deck.main = deck.main ?? new List<string>();
            deck.extra = deck.extra ?? new List<string>();
            Saved = true;
            SaveError = "";
            Rebuild();
        }

        public static DeckEditModel ForCatalog(SavedDeck deck, DeckStore store) => new DeckEditModel(deck, store, DeckCatalog.NameOf, DeckCatalog.IsExtra);

        public SavedDeck Deck => deck;
        public int MainCount => deck.main.Count;
        public int ExtraCount => deck.extra.Count;
        public IReadOnlyList<DeckRow> Rows => rows;
        public string SaveError { get; private set; }   // "" = the last save worked (or nothing was changed yet)
        public bool Saved { get; private set; }

        public bool CanUndo => history.Count > 0;
        public int UndoDepth => history.Count;

        public int Copies(string name) => copies.TryGetValue(name ?? "", out int n) ? n : 0;
        public int CopiesOfCode(string code) => byCode.TryGetValue(code ?? "", out int n) ? n : 0;

        // "" = one more copy of this card can be added; otherwise the reason in plain words.
        public string CanAdd(string code)
        {
            string name = string.IsNullOrEmpty(code) || code.Length > DeckValidator.MaxCodeLength ? null : nameOf(code);
            if (name == null) return UnknownReason;
            if (Copies(name) >= DeckValidator.MaxCopies) return CopiesReason;
            bool extra = isExtra(code);
            if (extra && ExtraCount >= DeckValidator.MaxExtra) return ExtraFullReason;
            if (!extra && MainCount >= DeckValidator.MaxMain) return MainFullReason;
            if (MainCount + ExtraCount >= DeckValidator.MaxEntries) return TotalFullReason;
            return "";
        }

        // Adds one copy and saves. Returns "" or the reason the card was not added; a failed save is not a refusal (see SaveError).
        public string Add(string code)
        {
            string reason = CanAdd(code);
            if (reason.Length > 0) return reason;
            Snapshot();
            (isExtra(code) ? deck.extra : deck.main).Add(code);
            Changed();
            return "";
        }

        // Removes one copy of this exact card code.
        public string Remove(string code)
        {
            if (!deck.main.Contains(code) && !deck.extra.Contains(code)) return "This card is not in the deck.";
            Snapshot();
            if (!deck.main.Remove(code)) deck.extra.Remove(code);
            Changed();
            return "";
        }

        public string Clear()
        {
            if (deck.main.Count +deck.extra.Count > 0) Snapshot();
            deck.main.Clear();
            deck.extra.Clear();
            Changed();
            return "";
        }

        // Takes back the last change (at most MaxUndo of them) and saves the deck as it was.
        public string Undo()
        {
            if (history.Count == 0) return "Nothing to undo.";
            var last = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            deck.main.Clear(); deck.main.AddRange(last.main);
            deck.extra.Clear(); deck.extra.AddRange(last.extra);
            Changed();
            return "";
        }

        private void Snapshot()
        {
            history.Add((deck.main.ToArray(), deck.extra.ToArray()));
            if (history.Count > MaxUndo) history.RemoveAt(0);
        }

        // The name is checked and trimmed by the store; the shown name changes only when it was saved.
        public string Rename(string name)
        {
            var renamed = new SavedDeck { id = deck.id, name = name ?? "", main = deck.main, extra = deck.extra };
            string error = store.Save(renamed);
            if (error.Length > 0) return error;
            deck.name = renamed.name;
            Saved = true; SaveError = "";
            return "";
        }

        private void Changed()
        {
            Rebuild();
            string error = store.Save(deck);   // the whole deck every time, so a failed save is made good by the next change
            Saved = error.Length == 0;
            SaveError = error;
        }

        private void Rebuild()
        {
            rows.Clear();
            copies.Clear();
            byCode.Clear();
            foreach (var list in new[] { deck.main, deck.extra }) foreach (string code in list) byCode[code] = (byCode.TryGetValue(code, out int n) ? n : 0) + 1;
            AddRows(deck.main, false);
            AddRows(deck.extra, true);
        }

        private void AddRows(List<string> codes, bool extra)
        {
            foreach (var group in codes.GroupBy(c => nameOf(c) ?? c).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase).ThenBy(g => g.Key, StringComparer.Ordinal))
            {
                copies[group.Key] = (copies.TryGetValue(group.Key, out int n) ? n : 0) + group.Count();
                rows.Add(new DeckRow(group.Min(c => c), group.Key, group.Count(), extra));
            }
        }
    }
}
