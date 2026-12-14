using System;
using System.Collections.Generic;

namespace DuelChaos.View
{
    // A deck of the player. Cards are image codes ("TC017"), one entry per copy, so a deck file stays valid when a card is renamed.
    // A deck that breaks the deck rules is still a deck (a draft): DeckCatalog.Problems says whether it can be played.
    [Serializable]
    public class SavedDeck
    {
        public int version = DeckStore.Version;
        public string id = "";
        public string name = "";
        public List<string> main = new List<string>();
        public List<string> extra = new List<string>();
    }
}
