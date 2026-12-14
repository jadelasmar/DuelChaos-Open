using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    public class DeckCatalogTests
    {
        private const string DrawTwo = "S01";   // a sample card: in the game

        [Test]
        public void A_card_that_is_not_built_yet_is_not_in_the_pool()
        {
            // Every card of the data is in the game now (Stop 8, InGamePoolTests): a card that is not built exists only as a code the data does not know.
            Assert.IsNull(DeckCatalog.NameOf("ZZZ999"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("NOPE")]
        public void An_unknown_code_has_no_name(string code) => Assert.IsNull(DeckCatalog.NameOf(code));

        [Test]
        public void The_pool_is_every_card_that_is_in_the_game()
        {
            var inGame = CardDatabase.All.Where(data => CardFactory.IsInGame(CardFactory.FromData(data))).Select(data => data.image_code);
            Assert.IsTrue(inGame.All(code => DeckCatalog.NameOf(code) != null));
        }

        [Test]
        public void Duplicate_returns_null_and_the_reason_when_the_store_is_full()
        {
            string folder = Path.Combine(Path.GetTempPath(), "duelchaos-decks-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new DeckStore(folder);
                for (int i = 0; i < DeckStore.MaxDecks; i++) store.Save(new SavedDeck { id = DeckStore.NewId(), name = "d" + i });
                Assert.IsNull(DeckCatalog.Duplicate(CardFactory.StarterDecks()[0], store, out string error));
                Assert.IsNotEmpty(error);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        // ---- unparked (Part 3) ----
        [Test] public void A_card_in_the_game_has_a_name() => Assert.AreEqual("Draw Two", DeckCatalog.NameOf(DrawTwo));
        [Test]
        public void Duplicate_makes_a_new_saved_copy_and_leaves_the_original_alone()
        {
            string folder = Path.Combine(Path.GetTempPath(), "duelchaos-decks-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new DeckStore(folder);
                var ground = CardFactory.StarterDecks()[0];
                var copy = DeckCatalog.Duplicate(ground, store, out string error);
                Assert.AreEqual("", error);
                Assert.AreNotEqual(ground.id, copy.id);
                Assert.AreEqual("Ground copy", copy.name);
                CollectionAssert.AreEqual(ground.main, copy.main);
                copy.main.Add("X");
                Assert.AreNotEqual(ground.main.Count, copy.main.Count, "the copy shares its list with the original");
                var saved = store.LoadAll().Single();
                Assert.AreEqual(copy.id, saved.id);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }
        // 63 cards are above the 60 a main deck may hold (DeckValidator.MaxMain): such a deck is kept as a draft, but it cannot play until three cards go.
        [Test]
        public void The_starter_decks_are_legal_and_a_list_three_cards_too_long_is_not()
        {
            foreach (var deck in CardFactory.StarterDecks()) Assert.IsEmpty(DeckCatalog.Problems(deck), deck.name + " breaks the deck rules");
            var main = DeckCatalog.Pool.Where(d => !DeckCatalog.IsExtra(d.image_code)).Take(21).SelectMany(d => Enumerable.Repeat(d.image_code, 3)).ToList();
            Assert.AreEqual(63, main.Count);
            var tooLong = new SavedDeck { main = main };
            Assert.AreEqual(new[] { Engine.DeckProblemKind.MainTooLarge }, DeckCatalog.Problems(tooLong).Select(p => p.Kind).ToArray());
        }
        [Test]
        public void Problems_of_a_short_deck_name_the_size_and_the_unknown_card()
        {
            var deck = new SavedDeck { main = new System.Collections.Generic.List<string> { DrawTwo, "NOPE" } };
            var kinds = DeckCatalog.Problems(deck).Select(p => p.Kind).ToArray();
            CollectionAssert.AreEquivalent(new[] { Engine.DeckProblemKind.MainTooSmall, Engine.DeckProblemKind.UnknownCard }, kinds);
        }
        [Test] public void The_code_is_not_case_sensitive() => Assert.IsNotNull(DeckCatalog.NameOf(DrawTwo.ToLowerInvariant()));
        // The starter decks ship in Resources/StarterDecks (Docs/project-status.md).
        [Test]
        public void The_three_starter_decks_have_the_cards_of_their_files_and_only_cards_that_are_in_the_game()
        {
            var decks = CardFactory.StarterDecks();
            CollectionAssert.AreEqual(new[] { "Ground", "Sky", "Tide" }, decks.Select(d => d.name).ToArray());
            CollectionAssert.AreEqual(new[] { 40, 40, 40 }, decks.Select(d => d.main.Count).ToArray());
            CollectionAssert.AreEqual(new[] { 2, 2, 0 }, decks.Select(d => d.extra.Count).ToArray());
            foreach (var deck in decks) Assert.IsTrue(deck.main.Concat(deck.extra).All(code => DeckCatalog.NameOf(code) != null), deck.name);
        }

    }
}
