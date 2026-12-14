using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // One item of the deck grid: a group header (Monsters 24) or a card (picture, name, count). A deck card's Count = its copies in the deck; a vault card's
    // (IsVault: a card of the pool) = the copies the deck may still take.
    public readonly struct DeckEntry
    {
        public readonly bool IsHeader, IsVault;
        public readonly string Text, Code;   // Text = the header's words or the card's name
        public readonly int Count;
        public readonly CardFrame Frame;      // the colour of the card's face while its picture is not there
        public DeckEntry(bool header, string text, string code, int count, CardFrame frame, bool vault = false)
        { IsHeader = header; IsVault = vault; Text = text; Code = code; Count = count; Frame = frame; }
    }

    // Everything the deck builder screen knows, with no Unity objects (so a test drives it against a temp folder, and a Compact layout can use it as it is): the
    // decks (DeckListModel), the deck being edited (DeckEditModel), the card pool with its search and filters (CardPoolModel), the card shown in the details
    // panel, the verdict on the deck, and every action as a call that returns "" or the reason it did not happen in plain words.
    // The grid (Jad, 2026-11-22) is one list: each group of the deck (Monsters, Spells, Traps, Extra deck) followed by its vault, the copies of that kind the
    // deck may still take (every card of the pool, up to the copy limit); an empty group or vault has no header. The filters (Pool) apply to both.
    // Revision grows with every change a view has to redraw for (the deck, the deck choice, the selection).
    public sealed class DeckBuilderModel
    {
        private static readonly string[] InDeck = { "Not in deck", "In deck x1", "In deck x2", "In deck x3" };   // made once: a scrolling grid binds them with no garbage
        private static readonly string[] Copies = { "In your deck: 0 of 3 copies", "In your deck: 1 of 3 copies", "In your deck: 2 of 3 copies", "In your deck: 3 of 3 copies" };
        private static readonly string[] Groups = { "Monsters", "Spells", "Traps", "Extra deck" };
        private static readonly string[] Vaults = { "Monster vault", "Spell vault", "Trap vault", "Extra vault" };

        private readonly DeckStore store;
        private readonly List<DeckEntry> entries = new List<DeckEntry>();
        private readonly List<DeckRow>[] deckGroups = { new List<DeckRow>(), new List<DeckRow>(), new List<DeckRow>(), new List<DeckRow>() };
        private readonly List<DeckEntry>[] vaultGroups = { new List<DeckEntry>(), new List<DeckEntry>(), new List<DeckEntry>(), new List<DeckEntry>() };

        public DeckBuilderModel(DeckStore store, string deckId = null)
        {
            this.store = store;
            Decks = new DeckListModel(store);
            if (deckId != null) Decks.SelectId(deckId);
            OpenTiming.Mark("decks");
            Pool = new CardPoolModel(DeckCatalog.Pool);
            OpenTiming.Mark("poolModel");
            Open();
        }

        // A filter or the search changed: both grids are made again.
        public void Refilter() => Refresh();

        public DeckListModel Decks { get; }
        public CardPoolModel Pool { get; }
        public DeckEditModel Edit { get; private set; }
        public string SelectedCode { get; private set; }
        public int Revision { get; private set; }
        public IReadOnlyList<DeckEntry> Entries => entries;        // the deck and its vaults, grouped, through the filters
        public int ShownInDeck { get; private set; }               // the distinct deck cards the grid shows, and how many the deck has
        public int ShownInVault { get; private set; }              // the vault cards the grid shows
        public int DeckCards { get; private set; }
        public int Monsters { get; private set; }
        public int Spells { get; private set; }
        public int Traps { get; private set; }
        public bool Legal { get; private set; }
        public string Reason { get; private set; } = "";   // why the deck is not legal (the first problem), "" when it is
        public PoolCard Selected => Pool.CardOf(SelectedCode);

        public SavedDeck Deck => Edit.Deck;
        public string SaveStatus => Edit.Saved ? "Saved" : "Not saved";

        public static string InDeckText(int copies) => InDeck[System.Math.Clamp(copies, 0, 3)];
        public static string CopiesText(int copies) => Copies[System.Math.Clamp(copies, 0, 3)];

        public int CopiesInDeck(PoolCard card) => Edit.Copies(card.Name);


        // ---- selection ----

        public void Select(string code)
        {
            if (code == SelectedCode) return;
            SelectedCode = code;
            Revision++;
        }

        // ---- the deck ----

        // The selected card goes into the deck (one copy). "" or the reason.
        public string AddSelected() => SelectedCode == null ? "Pick a card first." : Changed(Edit.Add(SelectedCode));

        public string RemoveSelected() => SelectedCode == null ? "Pick a card first." : Changed(Edit.Remove(CopyToRemove(SelectedCode)));

        public string Remove(string code) => Changed(Edit.Remove(code));

        public string Add(string code) => Changed(Edit.Add(code));

        public string Undo() => Changed(Edit.Undo());

        public string Clear() => Changed(Edit.Clear());

        // The card a minus on a card of this NAME removes: the exact code if it is in the deck, else any copy of the same name.
        private string CopyToRemove(string code)
        {
            string name = DeckCatalog.NameOf(code);
            var row = Edit.Rows.FirstOrDefault(r => r.Name == name);
            return row.Name == null ? code : row.Code;
        }

        // ---- the decks ----

        public void SwitchDeck(string id)
        {
            Decks.SelectId(id);
            Open();
        }

        public string NewDeck() => Opened(Decks.NewDeck());

        public string DuplicateDeck() => Opened(Decks.DuplicateCurrent());

        public string RenameDeck(string name)
        {
            string error = Decks.RenameCurrent(name);
            if (error.Length == 0) Open();
            return error;
        }

        public string DeleteDeck() => Opened(Decks.DeleteCurrent());

        // Clipboard text becomes a new deck, which is then open.
        public string Import(string text) => Opened(Decks.Import(text));

        public string Export() => Decks.ExportCurrent();

        private string Opened(string error)
        {
            if (error.Length == 0) Open();
            return error;
        }

        private string Changed(string error)
        {
            if (error.Length == 0) Refresh();
            return error;
        }

        private void Open()
        {
            Edit = DeckEditModel.ForCatalog(Decks.Current, store);
            Refresh();
        }

        // The group of a card: 0 monsters, 1 spells, 2 traps, 3 extra deck.
        private static int GroupOf(CardFrame? frame, bool extra) => extra ? 3 : frame == CardFrame.Spell ? 1 : frame == CardFrame.Trap ? 2 : 0;

        // After any change of the deck or of a filter: the grid's list, the counts and the verdict.
        public void Refresh()
        {
            entries.Clear();
            foreach (var group in deckGroups) group.Clear();
            foreach (var group in vaultGroups) group.Clear();
            int mainMonsters = 0, mainSpells = 0, mainTraps = 0;
            ShownInDeck = ShownInVault = DeckCards = 0;
            foreach (var row in Edit.Rows)
            {
                DeckCards++;
                var card = Pool.CardOf(row.Code);
                if (card != null ? !Pool.Matches(card) : Pool.AnyActive) continue;   // (the counts below are the whole deck's, the grid shows what the filters let through)
                ShownInDeck++;
                deckGroups[GroupOf(card?.Frame, row.IsExtra)].Add(row);
            }
            // The card pool: every card the filters let through (Pool.Results is already sorted), as many copies as the deck may still take.
            foreach (var card in Pool.Results)
            {
                int spare = DeckValidator.MaxCopies - Edit.CopiesOfCode(card.Code);
                if (spare <= 0) continue;
                ShownInVault++;
                vaultGroups[GroupOf(card.Frame, DeckCatalog.IsExtra(card.Code))].Add(new DeckEntry(false, card.Name, card.Code, spare, card.Frame, vault: true));
            }
            foreach (var row in Edit.Rows)
            {
                if (row.IsExtra) continue;
                string kind = DeckCatalog.DataOf(row.Code)?.stats?.category;
                if (kind == "Spell") mainSpells += row.Count; else if (kind == "Trap") mainTraps += row.Count; else mainMonsters += row.Count;
            }
            Monsters = mainMonsters; Spells = mainSpells; Traps = mainTraps;
            for (int g = 0; g < Groups.Length; g++)
            {
                AddGroup(Groups[g], deckGroups[g]);
                AddVault(Vaults[g], vaultGroups[g]);
            }

            var problems = DeckCatalog.Problems(Edit.Deck);
            Legal = problems.Count == 0;
            Reason = Legal ? "" : problems[0].ToString();
            Revision++;
        }

        private void AddGroup(string title, List<DeckRow> rows)
        {
            if (rows.Count == 0) return;
            int total = 0;
            foreach (var row in rows) total += row.Count;
            entries.Add(new DeckEntry(true, $"{title}  {total}", null, 0, CardFrame.Normal));
            rows.Sort(ByPoolOrder);
            foreach (var row in rows)
            {
                var card = Pool.CardOf(row.Code);
                entries.Add(new DeckEntry(false, row.Name, row.Code, row.Count, card != null ? card.Frame : CardFrame.Normal));
            }
        }

        // A vault's header counts its spare copies.
        private void AddVault(string title, List<DeckEntry> cards)
        {
            if (cards.Count == 0) return;
            int total = 0;
            foreach (var card in cards) total += card.Count;
            entries.Add(new DeckEntry(true, $"{title}  {total}", null, 0, CardFrame.Normal, vault: true));
            entries.AddRange(cards);
        }

        // The deck grid follows the pool's sort (a card the pool does not know goes by its name).
        private int ByPoolOrder(DeckRow a, DeckRow b)
        {
            var x = Pool.CardOf(a.Code); var y = Pool.CardOf(b.Code);
            return x != null && y != null ? Pool.Compare(x, y) : string.Compare(a.Name, b.Name, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
