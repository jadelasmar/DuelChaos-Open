using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // Builds engine cards from the card database, and decks from them.
    // The engine has no idea where a card comes from: it only gets a Card with stats (and Code, to find the picture again).
    public static class CardFactory
    {
        // One new engine card for a database entry (the engine builds it: CardBuilder).
        public static Card FromData(CardData data) => CardBuilder.FromData(data);

        // A card is in the game when it has a built effect or is a Normal monster (no effect to build); no list to keep. A card whose effect settings name a block that is not built stays out of the game
        // (EffectStatus NotBuilt), and EveryCardIsInTheGameTests fails for it, so a new card with an unknown block is noticed at once.
        public static bool IsInGame(Card card) => card.EffectStatus == EffectStatus.None || card.EffectStatus == EffectStatus.Real;

        // Every card that is in the game, once, in the order of cards.json (all of them: no deck file decides what is in the game).
        public static List<Card> BuiltCards() => DeckCatalog.Pool.Select(FromData).ToList();

        // The starter decks that ship (BuiltInDecks), by id: the tests and the smoke test use them as real decks of real cards.

        // A starter deck's name, from its id.
        public static string DeckName(string id) => Find(id).name;

        // The image code of every card of the main deck, once per copy.
        public static List<string> DeckCodesFromFile(string id) => new List<string>(Find(id).main);

        // The image code of every card of the Extra Deck: the Fusion Monsters of the deck.
        public static List<string> ExtraDeckCodesFromFile(string id) => new List<string>(Find(id).extra);

        public static List<SavedDeck> StarterDecks() => BuiltInDecks.All();

        // The starter decks are legal as they ship: the same list (kept for the callers that ask for decks that can be played).
        public static List<SavedDeck> PlayableStarterDecks() => BuiltInDecks.All();

        public static List<Card> MakeDeckFromFile(string id) => DeckCodesFromFile(id).Select(FromCode).Where(IsInGame).ToList();

        public static List<Card> MakeExtraDeckFromFile(string id) => ExtraDeckCodesFromFile(id).Select(FromCode).Where(IsInGame).ToList();

        private static SavedDeck Find(string id) =>
            BuiltInDecks.All().FirstOrDefault(deck => deck.id == id) ?? throw new ArgumentException("No starter deck " + id);

        // The folder with Docs/ in it. A Multiplayer Play Mode virtual player runs in a copy of the project under <real project>/Library/VP/...
        // that only links Assets, Packages and ProjectSettings, so there the real project folder is the part before "Library".
        public static string ProjectRoot
        {
            get
            {
                string root = System.IO.Path.GetDirectoryName(UnityEngine.Application.dataPath);
                int clone = root.IndexOf(System.IO.Path.DirectorySeparatorChar + "Library" + System.IO.Path.DirectorySeparatorChar + "VP", System.StringComparison.Ordinal);
                if (clone < 0) clone = root.IndexOf("/Library/VP", System.StringComparison.Ordinal);
                return clone >= 0 ? root.Substring(0, clone) : root;
            }
        }

        public static Card FromCode(string codeOrName) => FromData(CardDatabase.Find(codeOrName));
    }
}
