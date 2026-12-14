using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // Deck list (deck builder stop 2): what the list holds and what each action does to the store. The decks are the player's own (the server mirror in the game),
    // none is built in. Never touches the real persistentDataPath.
    public class DeckListModelTests
    {
        private string folder;
        private DeckStore store;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "duelchaos-decklist-" + System.Guid.NewGuid().ToString("N"));
            store = new DeckStore(folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private DeckListModel Model() => new DeckListModel(store);

        // A list with one deck of the player's, named "x", selected.
        private DeckListModel OneDeck()
        {
            store.Save(Own("x"));
            return Model();
        }

        private static SavedDeck Own(string name, IEnumerable<string> main = null) =>
            new SavedDeck { id = DeckStore.NewId(), name = name, main = (main ?? new[] { "TC017" }).ToList() };

        // The 40 cards of the Ground starter deck: a deck that can be played.
        private static List<string> GoodMain => CardFactory.StarterDecks().First(d => d.name == "Ground").main;

        // ---- contents and order ----

        [Test]
        public void TheDecksAreTheStoresByName()
        {
            store.Save(Own("zeta")); store.Save(Own("Alpha")); store.Save(Own("mid"));
            var decks = Model().Decks;
            CollectionAssert.AreEqual(new[] { "Alpha", "mid", "zeta" }, decks.Select(d => d.name).ToArray());
        }

        [Test]
        public void AnEmptyStoreGetsOneEmptyDeckToBuildIn()
        {
            var model = Model();
            Assert.AreEqual(0, model.Selected);
            Assert.AreEqual(1, model.OwnCount);
            Assert.AreEqual("New deck", model.Current.name);
            Assert.IsEmpty(model.Current.main);
        }

        [Test]
        public void SelectingOutsideTheListIsIgnored()
        {
            store.Save(Own("a")); store.Save(Own("b")); store.Save(Own("c"));
            var model = Model();
            model.Select(2);
            model.Select(-1); model.Select(999);
            Assert.AreEqual(2, model.Selected);
        }

        // ---- tags and status ----

        [Test]
        public void ALongListOfProblemsIsCutAtTheLimitWithTheRestCounted()
        {
            var deck = Own("bad", Enumerable.Range(0, 10).Select(i => "BAD" + i));
            var lines = DeckListModel.ProblemLines(deck, 4);
            Assert.AreEqual(5, lines.Count);
            Assert.AreEqual("and 7 more problems.", lines.Last());
        }

        // ---- new, duplicate ----

        [Test]
        public void NewMakesASavedEmptyDraftWithADefaultNameAndSelectsIt()
        {
            var model = Model();   // (an empty store starts with "New deck")
            Assert.AreEqual("", model.NewDeck());
            Assert.AreEqual("", model.NewDeck());
            Assert.AreEqual(3, model.OwnCount);
            CollectionAssert.AreEquivalent(new[] { "New deck", "New deck 2", "New deck 3" }, store.LoadAll().Select(d => d.name).ToArray());
            Assert.AreEqual("New deck 3", model.Current.name);
            Assert.IsEmpty(model.Current.main);
            Assert.AreEqual("DRAFT", DeckListModel.Tag(model.Current));
        }

        // ---- rename ----

        [Test]
        public void RenameChangesTheNameInTheStoreAndKeepsTheSelection()
        {
            var model = OneDeck();
            string id = model.Current.id;
            Assert.AreEqual("", model.RenameCurrent("  Fire deck  "));
            Assert.AreEqual("Fire deck", model.Current.name);
            Assert.AreEqual(id, model.Current.id);
            Assert.AreEqual("Fire deck", store.LoadAll().Single().name);
        }

        [TestCase("")]
        [TestCase("   ")]
        public void AnEmptyNameIsRefusedAndTheOldNameStays(string name)
        {
            var model = OneDeck();
            Assert.AreNotEqual("", model.RenameCurrent(name));
            Assert.AreEqual("x", model.Current.name);
            Assert.AreEqual("x", store.LoadAll().Single().name);
        }

        [Test]
        public void AFortyCharacterNameIsAcceptedAndFortyOneIsRefused()
        {
            var model = OneDeck();
            Assert.AreEqual("", model.RenameCurrent(new string('a', 40)));
            Assert.AreEqual(40, store.LoadAll().Single().name.Length);
            StringAssert.Contains("40", model.RenameCurrent(new string('b', 41)));
            Assert.AreEqual(new string('a', 40), model.Current.name);
        }

        // ---- delete ----

        [Test]
        public void DeleteRemovesTheFileAndSelectsTheDeckThatTookItsPlace()
        {
            store.Save(Own("a")); store.Save(Own("b")); store.Save(Own("c"));
            var model = Model();
            model.Select(1);
            Assert.AreEqual("", model.DeleteCurrent());
            Assert.AreEqual(2, store.LoadAll().Count);
            Assert.AreEqual("c", model.Current.name);
            model.DeleteCurrent();
            Assert.AreEqual("a", model.Current.name, "the last one was deleted: the one before it is selected");
        }

        [Test]
        public void DeletingTheLastDeckLeavesANewEmptyOneToBuildIn()
        {
            var model = OneDeck();
            Assert.AreEqual("", model.DeleteCurrent());
            Assert.AreEqual(1, model.OwnCount);
            Assert.AreEqual("New deck", model.Current.name);
        }

        // ---- the 50-deck cap ----

        // ---- import and export ----

        public static IEnumerable<TestCaseData> BadImports()
        {
            yield return new TestCaseData("", "empty").SetName("Empty");
            yield return new TestCaseData("   \n  ", "empty").SetName("OnlyWhitespace");
            yield return new TestCaseData(new string('x', 64 * 1024 + 1), "too large").SetName("Oversize");
            yield return new TestCaseData(string.Join("\n", Enumerable.Repeat("1 Gilded Keeper | TC017", 201)), "Too many lines").SetName("TwoHundredAndOneLines");
            yield return new TestCaseData("2 Nothing | ZZZ999 | Spell", "ZZZ999").SetName("UnknownCardCode");
            yield return new TestCaseData("76 Gilded Keeper | TC017", "76 copies").SetName("SeventySixCopies");
            yield return new TestCaseData("just some words\nand more", "No cards found").SetName("NoCardLines");
        }

        [TestCaseSource(nameof(BadImports))]
        public void ABadImportIsRefusedInPlainWordsAndSavesNothing(string text, string expected)
        {
            var model = OneDeck();
            string error = null;
            Assert.DoesNotThrow(() => error = model.Import(text));
            StringAssert.Contains(expected, error);
            Assert.AreEqual(1, model.OwnCount);
            Assert.AreEqual(1, store.LoadAll().Count);
        }

        [Test]
        public void ImportNamesAtMostThreeUnknownCodesAndCutsALongCode()
        {
            string error = Model().Import("1 A | AAA1\n1 B | BBB2\n1 C | CCC3\n1 D | DDD4\n1 E | " + new string('Z', 200));
            StringAssert.Contains("AAA1", error);
            StringAssert.DoesNotContain("DDD4", error);
            Assert.Less(error.Length, 200);
        }

        // ---- notices ----

        [Test]
        public void ACorruptFileIsRenamedAndReportedAsANotice()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "abc.json"), "{ not json");
            var model = Model();
            Assert.AreEqual(1, model.Notices.Count);
            StringAssert.Contains("abc.json", model.Notices[0]);
            Assert.IsTrue(File.Exists(Path.Combine(folder, "abc.json.bad")));
        }

        [Test]
        public void ADeckFromANewerVersionIsLeftInPlaceAndReported()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "abc.json"), "{\"version\":99,\"id\":\"abc\",\"name\":\"Future\"}");
            var model = Model();
            StringAssert.Contains("newer version", model.Notices.Single());
            Assert.IsTrue(File.Exists(Path.Combine(folder, "abc.json")));
            Assert.IsFalse(model.Decks.Any(d => d.id == "abc"));
        }

        // ---- unparked (Part 3) ----
        [Test]
        public void ACardThatIsNotInTheGameAndTooManyCopiesAreNamed()
        {
            var deck = Own("odd", GoodMain);
            deck.main.Add("ZZZ999");
            CollectionAssert.Contains(DeckListModel.ProblemLines(deck), "Card \"ZZZ999\" is not in the game.");
            var copies = Own("copies", Enumerable.Repeat("S01", 4).Concat(GoodMain.Where(c => c != "S01").Take(40)));
            CollectionAssert.Contains(DeckListModel.ProblemLines(copies), "Draw Two: 4 copies, maximum is 3.");
        }
        [Test]
        public void ADeckThatIsTooBigAndOneWithTooManyExtraCardsSaySo()
        {
            var big = Own("big", Enumerable.Range(0, 61).Select(i => GoodMain[i % GoodMain.Count]));
            Assert.IsTrue(DeckListModel.ProblemLines(big).Any(l => l.StartsWith("Main deck has 61 cards, maximum is 60")));
            var extra = Own("extra", GoodMain.Take(40));   // (a full 60 + 16 passes the 75-entry cap first)
            extra.extra = Enumerable.Repeat("S01", 16).ToList();
            Assert.IsTrue(DeckListModel.ProblemLines(extra).Any(l => l.StartsWith("Extra deck has 16 cards, maximum is 15")));
        }
        [Test]
        public void ADeckThatIsTooSmallSaysSoInPlainWords()
        {
            var lines = DeckListModel.ProblemLines(Own("small", GoodMain.Take(10)));
            CollectionAssert.Contains(lines, "Main deck has 10 cards, minimum is 40.");
        }
        [Test]
        public void AValidDeckHasNoProblemLines() => Assert.IsEmpty(DeckListModel.ProblemLines(Own("ok", GoodMain)));
        [Test]
        public void DuplicatingADeckGivesASavedCopyThatIsSelectedAndKeepsTheOriginal()
        {
            store.Save(Own("Source", GoodMain));
            var model = Model();
            var source = model.Current;
            Assert.AreEqual("", model.DuplicateCurrent());
            Assert.AreEqual("Source copy", model.Current.name);
            CollectionAssert.AreEqual(source.main, model.Current.main);
            Assert.AreEqual(2, store.LoadAll().Count);
        }
        [Test]
        public void ExportThenImportGivesTheSameCards()
        {
            store.Save(Own("src", GoodMain));
            var model = Model();
            var source = model.Current;
            string text = model.ExportCurrent();
            Assert.AreEqual("", model.Import(text));
            CollectionAssert.AreEqual(source.main.OrderBy(c => c), model.Current.main.OrderBy(c => c));
            CollectionAssert.AreEqual(source.extra, model.Current.extra);
        }
        [Test]
        public void ImportMakesADeckFromClipboardTextAndSelectsIt()
        {
            var model = OneDeck();
            Assert.AreEqual("", model.Import("3 Draw Two | S01 | Spell\n## Extra Deck\n1 Merged Knight | F01 | Fusion"));
            Assert.AreEqual("Imported deck", model.Current.name);
            Assert.AreEqual(3, model.Current.main.Count);
            Assert.AreEqual(1, model.Current.extra.Count);
            Assert.AreEqual(2, store.LoadAll().Count);
        }
        [Test]
        public void TagsSayDraftOrReady()
        {
            Assert.AreEqual("DRAFT", DeckListModel.Tag(Own("small")));
            Assert.AreEqual("READY", DeckListModel.Tag(Own("ok", GoodMain)));
        }
        [Test]
        public void TheFiftyFirstDeckIsRefusedByNewDuplicateAndImportWithAClearMessage()
        {
            for (int i = 0; i < DeckStore.MaxDecks; i++) Assert.AreEqual("", store.Save(Own("deck " + i)));
            var model = Model();
            Assert.AreEqual(DeckStore.MaxDecks, model.OwnCount);
            StringAssert.Contains("50 decks", model.NewDeck());
            StringAssert.Contains("50 decks", model.DuplicateCurrent());
            StringAssert.Contains("50 decks", model.Import("3 Draw Two | S01"));
            Assert.AreEqual(DeckStore.MaxDecks, store.LoadAll().Count);
        }

    }
}
