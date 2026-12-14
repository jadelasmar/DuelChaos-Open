#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DuelChaos.View
{
    // The player's deck folder for a test: a temp folder holding the given decks, so a test never reads or writes the decks of this PC.
    // Editor only: tests of both test assemblies use it.
    public sealed class TempDecks : IDisposable
    {
        public readonly string Folder = Path.Combine(Path.GetTempPath(), "duelchaos-decks-" + Guid.NewGuid().ToString("N"));
        public readonly List<SavedDeck> Decks = new List<SavedDeck>();
        private readonly string previous;

        public static TempDecks WithStarterDecks() => new TempDecks(CardFactory.PlayableStarterDecks());

        public TempDecks(IEnumerable<SavedDeck> decks)
        {
            previous = DeckStore.FolderOverride;
            DeckStore.FolderOverride = Folder;
            var store = new DeckStore(Folder);
            foreach (var deck in decks)
            {
                var copy = new SavedDeck { id = IdOf(deck.name), name = deck.name, main = new List<string>(deck.main), extra = new List<string>(deck.extra) };
                store.Save(copy);
                Decks.Add(copy);
            }
        }

        // The setup of a duel from these decks, one deck index for each seat (2 = a 1v1, 4 = a 2v2). The decks must be legal.
        public DuelSetup Setup(params int[] deckForSeat)
        {
            var setup = new DuelSetup(deckForSeat.Select(i => SeatDeck.From(Decks[i])));
            var problems = setup.Problems();
            if (problems.Count > 0) throw new InvalidOperationException(problems[0]);
            return setup;
        }

        private static string IdOf(string name) => new string(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());

        public void Dispose()
        {
            DeckStore.FolderOverride = previous;
            try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
#endif
