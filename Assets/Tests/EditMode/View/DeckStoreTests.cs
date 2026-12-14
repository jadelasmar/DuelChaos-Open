using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    public class DeckStoreTests
    {
        private string folder;
        private DeckStore store;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "duelchaos-decks-" + System.Guid.NewGuid().ToString("N"));
            store = new DeckStore(folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static SavedDeck Deck(string name = "My deck", int cards = 3) => new SavedDeck
        {
            id = DeckStore.NewId(), name = name,
            main = Enumerable.Range(0, cards).Select(i => "C" + i.ToString("000")).ToList(),
            extra = new System.Collections.Generic.List<string> { "F001" },
        };

        private string FileOf(SavedDeck deck) => Path.Combine(folder, deck.id + ".json");

        [Test]
        public void Saved_deck_loads_back_unchanged()
        {
            var deck = Deck();
            Assert.AreEqual("", store.Save(deck));
            var loaded = store.LoadAll().Single();
            Assert.AreEqual(deck.id, loaded.id);
            Assert.AreEqual("My deck", loaded.name);
            CollectionAssert.AreEqual(deck.main, loaded.main);
            CollectionAssert.AreEqual(deck.extra, loaded.extra);
        }

        [Test]
        public void Saving_the_same_id_again_replaces_the_deck_and_leaves_no_temp_file()
        {
            var deck = Deck();
            store.Save(deck);
            deck.name = "Renamed"; deck.main.Add("C999");
            Assert.AreEqual("", store.Save(deck));
            var loaded = store.LoadAll().Single();
            Assert.AreEqual("Renamed", loaded.name);
            Assert.AreEqual(4, loaded.main.Count);
            Assert.IsEmpty(Directory.GetFiles(folder).Where(f => !f.EndsWith(".json")));
        }

        [Test] public void A_deck_that_breaks_the_rules_still_saves_as_a_draft() => Assert.AreEqual("", store.Save(Deck(cards: 1)));

        [Test]
        public void The_fifty_first_new_deck_is_refused_but_an_existing_one_can_still_be_saved()
        {
            var first = Deck();
            store.Save(first);
            for (int i = 1; i < DeckStore.MaxDecks; i++) Assert.AreEqual("", store.Save(Deck("Deck " + i)));
            Assert.IsNotEmpty(store.Save(Deck("One too many")));
            Assert.AreEqual(DeckStore.MaxDecks, store.LoadAll().Count);
            first.name = "Edited";
            Assert.AreEqual("", store.Save(first));
        }

        [Test]
        public void Delete_removes_the_file()
        {
            var deck = Deck();
            store.Save(deck);
            Assert.IsTrue(store.Delete(deck.id));
            Assert.IsEmpty(store.LoadAll());
            Assert.IsFalse(store.Delete(deck.id));
        }

        [Test]
        public void Loading_a_missing_folder_gives_an_empty_list()
        {
            Assert.IsEmpty(store.LoadAll());
            Assert.IsEmpty(store.Report);
        }

        [Test]
        public void A_corrupt_file_is_renamed_to_bad_and_reported_and_the_other_decks_still_load()
        {
            var good = Deck("Good");
            store.Save(good);
            string badPath = Path.Combine(folder, "deadbeef.json");
            File.WriteAllText(badPath, "{ this is not json");
            var loaded = store.LoadAll();
            Assert.AreEqual(1, loaded.Count);
            Assert.AreEqual("Good", loaded[0].name);
            Assert.IsFalse(File.Exists(badPath));
            Assert.AreEqual("{ this is not json", File.ReadAllText(badPath + ".bad"));
            Assert.AreEqual(1, store.Report.Count);
            StringAssert.Contains("deadbeef", store.Report[0]);
        }

        [Test]
        public void A_second_corrupt_file_with_the_same_name_does_not_overwrite_the_first_bad_file()
        {
            string badPath = Path.Combine(folder, "deadbeef.json");
            Directory.CreateDirectory(folder);
            File.WriteAllText(badPath, "first");
            store.LoadAll();
            File.WriteAllText(badPath, "second");
            store.LoadAll();
            var kept = Directory.GetFiles(folder, "*.bad").Select(File.ReadAllText).OrderBy(t => t).ToArray();
            Assert.AreEqual(new[] { "first", "second" }, kept);
        }

        [Test]
        public void An_empty_file_counts_as_corrupt()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "empty.json"), "");
            Assert.IsEmpty(store.LoadAll());
            Assert.IsTrue(File.Exists(Path.Combine(folder, "empty.json.bad")));
        }

        [Test]
        public void A_file_over_the_size_cap_counts_as_corrupt()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "huge.json"), new string(' ', DeckStore.MaxFileBytes + 1));
            Assert.IsEmpty(store.LoadAll());
            Assert.IsTrue(File.Exists(Path.Combine(folder, "huge.json.bad")));
        }

        [Test]
        public void A_file_with_too_many_cards_counts_as_corrupt()
        {
            var deck = Deck(cards: 80);
            Directory.CreateDirectory(folder);
            File.WriteAllText(FileOf(deck), UnityEngine.JsonUtility.ToJson(deck));
            Assert.IsEmpty(store.LoadAll());
            Assert.IsTrue(File.Exists(FileOf(deck) + ".bad"));
        }

        [Test]
        public void A_deck_from_a_newer_version_stays_untouched_and_is_reported()
        {
            var deck = Deck();
            deck.version = DeckStore.Version + 1;
            Directory.CreateDirectory(folder);
            File.WriteAllText(FileOf(deck), UnityEngine.JsonUtility.ToJson(deck));
            Assert.IsEmpty(store.LoadAll());
            Assert.IsTrue(File.Exists(FileOf(deck)));
            Assert.AreEqual(1, store.Report.Count);
        }

        [Test]
        public void The_report_belongs_to_the_last_load()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "bad.json"), "nope");
            store.LoadAll();
            Assert.AreEqual(1, store.Report.Count);
            store.LoadAll();
            Assert.IsEmpty(store.Report);
        }

        [Test]
        public void The_id_comes_from_the_file_name_not_from_the_content()
        {
            var deck = Deck();
            string stem = DeckStore.NewId();
            deck.id = "../../escape";
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, stem + ".json"), UnityEngine.JsonUtility.ToJson(deck));
            Assert.AreEqual(stem, store.LoadAll().Single().id);
        }

        [TestCase("../escape")]
        [TestCase("a/b")]
        [TestCase("a\\b")]
        [TestCase("")]
        [TestCase("ABC")]
        public void An_unsafe_id_is_refused_and_nothing_is_written(string id)
        {
            var deck = Deck(); deck.id = id;
            Assert.IsNotEmpty(store.Save(deck));
            Assert.IsFalse(File.Exists(Path.Combine(Path.GetTempPath(), "escape.json")));
            Assert.IsEmpty(store.LoadAll());
        }

        [TestCase("")]
        [TestCase("   ")]
        public void A_blank_name_is_refused(string name) => Assert.IsNotEmpty(store.Save(Deck(name)));

        [Test] public void A_name_over_the_limit_is_refused() => Assert.IsNotEmpty(store.Save(Deck(new string('x', DeckStore.MaxNameLength + 1))));

        [Test]
        public void The_name_is_trimmed()
        {
            store.Save(Deck("  Padded  "));
            Assert.AreEqual("Padded", store.LoadAll().Single().name);
        }

        [Test] public void A_deck_with_more_cards_than_a_deck_can_hold_is_refused() => Assert.IsNotEmpty(store.Save(Deck(cards: Engine.DeckValidator.MaxEntries + 1)));

        [Test]
        public void A_write_that_cannot_happen_returns_the_reason_instead_of_throwing()
        {
            File.WriteAllText(folder, "a file where the folder should be");
            Assert.IsNotEmpty(new DeckStore(folder).Save(Deck()));
            File.Delete(folder);
        }

        [Test] public void New_ids_are_unique_and_safe() => Assert.AreEqual(100, Enumerable.Range(0, 100).Select(_ => DeckStore.NewId()).Distinct().Count(id => System.Text.RegularExpressions.Regex.IsMatch(id, "^[0-9a-f]{32}$")));
    }
}
