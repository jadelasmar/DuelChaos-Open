#if DEVTOOLS || UNITY_EDITOR
// Dev tools: compiled into the Editor and development builds only. Release builds leave this file out.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.View
{
    // Legal decks with no deck file of the player: the smoke test (-smoketest) and the tests that need decks to play. They are the starter decks that ship
    // (BuiltInDecks), seat by seat in order; a fourth seat gets the first deck again (two seats may play the same deck).
    public static class SmokeDecks
    {
        private static SavedDeck Starter(int index)
        {
            var decks = BuiltInDecks.All();
            if (decks.Count == 0) throw new InvalidOperationException("No starter deck in Resources/" + BuiltInDecks.ResourceFolder);
            return decks[index % decks.Count];
        }

        public static List<string> Main(int index = 0) => new List<string>(Starter(index).main);

        public static SeatDeck Deck(int index = 0) => new SeatDeck { Id = "smoke" + index, Name = "Smoke " + (index + 1), Main = Main(index), Extra = new List<string>(Starter(index).extra) };

        // seats = 2 (1v1) or 4 (2v2).
        public static DuelSetup Setup(int seats) => new DuelSetup(Enumerable.Range(0, seats).Select(i => Deck(i)));
    }
}
#endif
