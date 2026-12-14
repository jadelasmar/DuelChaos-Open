using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // Deck builder stop 3b: what editing a deck does (caps, extra routing, order, autosave). Fake card data, a temp folder, never persistentDataPath.
    public class DeckEditModelTests
    {
        private string folder;
        private DeckStore store;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "duelchaos-edit-" + Guid.NewGuid().ToString("N"));
            store = new DeckStore(folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            if (File.Exists(folder)) File.Delete(folder);
        }

        // C001..C060 = "Card 1".. (main), C001b = a second print of "Card 1"; F01..F20 = "Fusion 1".. (extra); anything else is unknown.
        private static string NameOf(string code)
        {
            if (code == "C001b") return "Card 1";
            if (code.Length == 4 && code[0] == 'C' && int.TryParse(code.Substring(1), out int n) && n >= 1 && n <= 99) return "Card " + n;
            if (code.Length == 3 && code[0] == 'F' && int.TryParse(code.Substring(1), out int f) && f >= 1 && f <= 20) return "Fusion " + f;
            return null;
        }
        private static bool IsExtra(string code) => code.StartsWith("F");
        private static string Main(int n) => "C" + n.ToString("000");
        private static string Fusion(int n) => "F" + n.ToString("00");

        private DeckEditModel Edit(SavedDeck deck = null, DeckStore withStore = null) =>
            new DeckEditModel(deck ?? new SavedDeck { id = DeckStore.NewId(), name = "Mine" }, withStore ?? store, NameOf, IsExtra);

        private static void AddMany(DeckEditModel m, IEnumerable<string> codes) { foreach (string c in codes) Assert.AreEqual("", m.Add(c), c); }

        // ---- routing and counts ----

        [Test]
        public void AFusionCardGoesToTheExtraDeckAndAnyOtherCardToTheMainDeck()
        {
            var m = Edit();
            m.Add(Main(1)); m.Add(Fusion(1));
            CollectionAssert.AreEqual(new[] { Main(1) }, m.Deck.main);
            CollectionAssert.AreEqual(new[] { Fusion(1) }, m.Deck.extra);
            Assert.AreEqual(1, m.MainCount);
            Assert.AreEqual(1, m.ExtraCount);
        }

        [Test]
        public void AnUnknownCardCodeIsRefusedWithAReasonAndChangesNothing()
        {
            var m = Edit();
            Assert.AreNotEqual("", m.CanAdd("NOPE"));
            Assert.AreNotEqual("", m.Add("NOPE"));
            Assert.AreNotEqual("", m.Add(null));
            Assert.AreNotEqual("", m.Add(""));
            Assert.AreEqual(0, m.MainCount + m.ExtraCount);
        }

        // ---- caps ----

        [Test]
        public void TheFourthCopyOfAName_IsRefusedWithThreeCopiesMax()
        {
            var m = Edit();
            for (int i = 0; i < 3; i++) Assert.AreEqual("", m.Add(Main(1)));
            Assert.AreEqual("3 copies max", m.CanAdd(Main(1)));
            Assert.AreEqual("3 copies max", m.Add(Main(1)));
            Assert.AreEqual(3, m.MainCount);
        }

        [Test]
        public void ACopyLimitCountsTheNameAcrossDifferentPrints()
        {
            var m = Edit();
            m.Add(Main(1)); m.Add("C001b"); m.Add(Main(1));
            Assert.AreEqual(3, m.Copies("Card 1"));
            Assert.AreEqual("3 copies max", m.CanAdd("C001b"));
        }

        [Test]
        public void TheCopyLimitCountsMainAndExtraTogether()
        {
            var deck = new SavedDeck { id = DeckStore.NewId(), name = "Mine", main = new List<string> { "F05" }, extra = new List<string> { "F05", "F05" } };
            var m = Edit(deck);
            Assert.AreEqual(3, m.Copies("Fusion 5"));
            Assert.AreEqual("3 copies max", m.CanAdd(Fusion(5)));
        }

        [Test]
        public void TheSixtyFirstMainCardIsRefused()
        {
            var m = Edit();
            AddMany(m, Enumerable.Range(1, 20).SelectMany(n => Enumerable.Repeat(Main(n), 3)));
            Assert.AreEqual(60, m.MainCount);
            Assert.AreEqual("Main deck full (60)", m.CanAdd(Main(21)));
            Assert.AreEqual(60, m.MainCount);
        }

        [Test]
        public void TheSixteenthExtraCardIsRefused()
        {
            var m = Edit();
            AddMany(m, Enumerable.Range(1, 5).SelectMany(n => Enumerable.Repeat(Fusion(n), 3)));
            Assert.AreEqual(15, m.ExtraCount);
            Assert.AreEqual("Extra deck full (15)", m.CanAdd(Fusion(6)));
        }

        [Test]
        public void AFullExtraDeckStillTakesMainCards_AndAFullMainDeckStillTakesExtraCards()
        {
            var m = Edit();
            AddMany(m, Enumerable.Range(1, 5).SelectMany(n => Enumerable.Repeat(Fusion(n), 3)));
            Assert.AreEqual("", m.CanAdd(Main(1)));
            var m2 = Edit();
            AddMany(m2, Enumerable.Range(1, 20).SelectMany(n => Enumerable.Repeat(Main(n), 3)));
            Assert.AreEqual("", m2.CanAdd(Fusion(1)));
        }

        [Test]
        public void TheTotalOfSeventyFiveIsNeverPassed()
        {
            var m = Edit();
            AddMany(m, Enumerable.Range(1, 20).SelectMany(n => Enumerable.Repeat(Main(n), 3)));
            AddMany(m, Enumerable.Range(1, 5).SelectMany(n => Enumerable.Repeat(Fusion(n), 3)));
            Assert.AreEqual(75, m.MainCount + m.ExtraCount);
            Assert.AreNotEqual("", m.CanAdd(Main(30)));
            Assert.AreNotEqual("", m.CanAdd(Fusion(9)));
        }

        [Test]
        public void ADraftBelowTheMinimumIsAllowedWhileEditing()
        {
            var m = Edit();
            Assert.AreEqual("", m.Add(Main(1)));
            Assert.AreEqual(1, m.MainCount);
            Assert.AreEqual("", m.CanAdd(Main(2)));
        }

        // ---- remove, clear ----

        [Test]
        public void RemovingTheLastCopyRemovesTheRowAndRemovingANameNotInTheDeckIsRefused()
        {
            var m = Edit();
            m.Add(Main(1)); m.Add(Main(1));
            Assert.AreEqual("", m.Remove(Main(1)));
            Assert.AreEqual(1, m.Rows.Single().Count);
            Assert.AreEqual("", m.Remove(Main(1)));
            Assert.IsEmpty(m.Rows);
            Assert.AreNotEqual("", m.Remove(Main(1)));
            Assert.AreEqual(0, m.MainCount);
        }

        [Test]
        public void RemovingAnExtraCardTakesItFromTheExtraDeck()
        {
            var m = Edit();
            m.Add(Fusion(2));
            Assert.AreEqual("", m.Remove(Fusion(2)));
            Assert.AreEqual(0, m.ExtraCount);
        }

        [Test]
        public void ClearEmptiesBothListsButKeepsTheNameAndId()
        {
            var m = Edit();
            m.Add(Main(1)); m.Add(Fusion(1));
            string id = m.Deck.id;
            Assert.AreEqual("", m.Clear());
            Assert.AreEqual(0, m.MainCount + m.ExtraCount);
            Assert.AreEqual("Mine", m.Deck.name);
            Assert.AreEqual(id, m.Deck.id);
            Assert.AreEqual(0, store.LoadAll().Single().main.Count);
        }

        // ---- rows ----

        [Test]
        public void RowsAreGroupedByNameWithCountsMainFirstThenExtraAndSortedByName()
        {
            var m = Edit();
            foreach (string code in new[] { Main(30), Main(2), Fusion(3), Main(30), Main(10), Fusion(1), Main(2), Main(2) }) m.Add(code);
            var rows = m.Rows;
            CollectionAssert.AreEqual(new[] { "Card 10", "Card 2", "Card 30", "Fusion 1", "Fusion 3" }, rows.Select(r => r.Name).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 3, 2, 1, 1 }, rows.Select(r => r.Count).ToArray());
            CollectionAssert.AreEqual(new[] { false, false, false, true, true }, rows.Select(r => r.IsExtra).ToArray());
        }

        [Test]
        public void TheOrderDoesNotDependOnTheOrderCardsWereAdded()
        {
            var codes = new[] { Main(5), Main(1), Main(9), "C001b", Fusion(2), Main(5), Fusion(1) };
            var a = Edit(); foreach (string c in codes) a.Add(c);
            var b = Edit(); foreach (string c in codes.Reverse()) b.Add(c);
            CollectionAssert.AreEqual(a.Rows.Select(r => r.Name + r.Count), b.Rows.Select(r => r.Name + r.Count));
            CollectionAssert.AreEqual(a.Rows.Select(r => r.Code), b.Rows.Select(r => r.Code));
        }

        [Test]
        public void ACardOfAnUnknownCodeInASavedDeckStillShowsAsARowAndCanBeRemoved()
        {
            var deck = new SavedDeck { id = DeckStore.NewId(), name = "Old", main = new List<string> { "GONE01", Main(1) } };
            var m = Edit(deck);
            CollectionAssert.Contains(m.Rows.Select(r => r.Name), "GONE01");
            Assert.AreEqual("", m.Remove("GONE01"));
            Assert.AreEqual(1, m.MainCount);
        }

        // ---- autosave ----

        [Test]
        public void EveryChangeIsSavedAndLoadsBackEqual()
        {
            var m = Edit();
            m.Add(Main(1)); m.Add(Fusion(1)); m.Add(Main(1)); m.Remove(Main(1));
            Assert.IsTrue(m.Saved);
            Assert.AreEqual("", m.SaveError);
            var loaded = store.LoadAll().Single();
            CollectionAssert.AreEqual(m.Deck.main, loaded.main);
            CollectionAssert.AreEqual(m.Deck.extra, loaded.extra);
        }

        [Test]
        public void ARefusedAddWritesNothing()
        {
            var m = Edit();
            m.Add("NOPE");
            Assert.IsFalse(Directory.Exists(folder));
        }

        [Test]
        public void ASaveThatFailsKeepsTheDeckInMemoryShowsAnErrorAndTheNextChangeRetries()
        {
            File.WriteAllText(folder, "a file where the folder should be");   // CreateDirectory fails
            var m = Edit();
            Assert.AreEqual("", m.Add(Main(1)), "the card is added even when it cannot be saved");
            Assert.IsFalse(m.Saved);
            Assert.AreNotEqual("", m.SaveError);
            Assert.AreEqual(1, m.MainCount);

            File.Delete(folder);   // the disk is fine again
            Assert.AreEqual("", m.Add(Main(2)));
            Assert.IsTrue(m.Saved);
            Assert.AreEqual("", m.SaveError);
            CollectionAssert.AreEqual(new[] { Main(1), Main(2) }, store.LoadAll().Single().main, "the retry saved both changes");
        }

        [Test]
        public void RenameSavesAndAnInvalidNameIsRefusedWithTheOldNameKept()
        {
            var m = Edit();
            m.Add(Main(1));
            Assert.AreEqual("", m.Rename("  New name "));
            Assert.AreEqual("New name", m.Deck.name);
            Assert.AreEqual("New name", store.LoadAll().Single().name);
            Assert.AreNotEqual("", m.Rename("   "));
            Assert.AreEqual("New name", m.Deck.name);
        }

        // ---- the real card data ----

        [Test]
        public void ForCatalog_RoutesEveryFusionCardOfThePoolToTheExtraDeckAndNothingElse()
        {
            var fusion = DeckCatalog.Pool.Where(c => c.stats.monster_kind == "Fusion").ToList();
            Assert.IsNotEmpty(fusion);
            var m = DeckEditModel.ForCatalog(new SavedDeck { id = DeckStore.NewId(), name = "Real" }, store);
            foreach (var card in DeckCatalog.Pool)
            {
                if (m.MainCount >= 60 || m.ExtraCount >= 15) m.Clear();   // the whole pool does not fit one deck
                int extraBefore = m.ExtraCount, mainBefore = m.MainCount;
                Assert.AreEqual("", m.Add(card.image_code), card.name);
                bool isFusion = card.stats.monster_kind == "Fusion";
                Assert.AreEqual(isFusion ? extraBefore + 1 : extraBefore, m.ExtraCount, card.name);
                Assert.AreEqual(isFusion ? mainBefore : mainBefore + 1, m.MainCount, card.name);
            }
        }


        // ---- unparked (Part 3) ----
        [Test]
        public void AValidFortyCardDeckBuiltFromThePoolSavesAndLoadsBackEqualAndPassesTheValidator()
        {
            var m = DeckEditModel.ForCatalog(new SavedDeck { id = DeckStore.NewId(), name = "Built from pool" }, store);
            foreach (var card in DeckCatalog.Pool.Where(c => c.stats.monster_kind != "Fusion").Take(20))
                for (int copy = 0; copy < 2; copy++) Assert.AreEqual("", m.Add(card.image_code));   // (the 38 sample cards that are not Fusion, two copies of 20)
            Assert.AreEqual(40, m.MainCount);
            var loaded = store.LoadAll().Single();
            CollectionAssert.AreEqual(m.Deck.main, loaded.main);
            Assert.IsEmpty(DeckCatalog.Problems(loaded));
            Assert.AreEqual("READY", DeckListModel.Tag(loaded));
        }
        [Test]
        public void TheGroundStarterDeckKeepsItsExtraCardsWhereTheDeckFilePutsThem()
        {
            var ground = CardFactory.StarterDecks().First(d => d.name == "Ground");
            Assert.AreEqual(2, ground.extra.Count);
            Assert.IsTrue(ground.extra.All(c => DeckCatalog.Pool.First(p => p.image_code == c).stats.monster_kind == "Fusion"));
            Assert.IsTrue(ground.main.All(c => DeckCatalog.Pool.First(p => p.image_code == c).stats.monster_kind != "Fusion"));
        }

    }
}
