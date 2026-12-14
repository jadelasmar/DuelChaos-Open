using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The decks a player may take into a LAN or online room: the player's own (the server mirror of a fake signed-in account), a deck that cannot be played is
    // listed with its reason, and nothing is built in or remembered.
    public class DeckPickModelTests
    {
        private TempDecks account;

        [SetUp] public void SetUp() => account = TempDecks.WithStarterDecks();
        [TearDown] public void TearDown() => account.Dispose();

        private static DeckStore Mirror => new DeckStore(DeckStore.DefaultFolder);

        [Test]
        public void The_list_is_the_account_s_decks_by_name_and_nothing_else()
        {
            var model = new DeckPickModel(Mirror);
            CollectionAssert.AreEqual(account.Decks.Select(d => d.name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase), model.Entries.Select(e => e.Deck.name));
        }

        [Test]
        public void A_draft_is_listed_with_the_first_problem_and_is_never_the_first_valid_deck()
        {
            var store = Mirror;
            Assert.AreEqual("", store.Save(new SavedDeck { id = "aaa-draft", name = "AAA draft", main = SmokeDecks.Main().Take(5).ToList() }));
            var model = new DeckPickModel(store);
            Assert.AreEqual("AAA draft", model.Entries[0].Deck.name);
            Assert.IsFalse(model.Entries[0].Valid);
            StringAssert.Contains("minimum", model.Entries[0].Note);
            Assert.AreEqual(1, model.FirstValid, "the draft is skipped");
        }

        [Test]
        public void An_empty_folder_has_no_decks_and_no_first_valid_deck()
        {
            string folder = Path.Combine(Path.GetTempPath(), "duelchaos-empty-" + Guid.NewGuid().ToString("N"));
            var model = new DeckPickModel(new DeckStore(folder));
            Assert.AreEqual(0, model.Entries.Count);
            Assert.AreEqual(-1, model.FirstValid);
        }

        // ---- unparked (Part 3) ----
        [Test]
        public void A_deck_that_can_be_played_is_valid_and_says_its_size()
        {
            var ground = new DeckPickModel(Mirror).Entries.First(e => e.Deck.name == "Ground");
            Assert.IsTrue(ground.Valid);
            StringAssert.Contains(" cards", ground.Note);
        }

    }
}
