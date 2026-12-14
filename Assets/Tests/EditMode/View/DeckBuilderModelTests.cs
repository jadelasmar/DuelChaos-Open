using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The deck builder's logic with no screen (it replaces the behaviour half of the old deck editor, pool and deck list view tests): legality and copy limits,
    // the extra deck, saving, undo (at most 50 steps), the grouped list, the verdict, search of the name and the effect text, the chips and drop-downs, and the
    // deck actions (new, duplicate, rename, delete, copy and paste of a code).
    public class DeckBuilderModelTests
    {
        private string folder;
        private DeckStore store;
        private string jadId, halfId;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "duelchaos-builder-" + Guid.NewGuid().ToString("N"));
            store = new DeckStore(folder);
            var jad = CardFactory.PlayableStarterDecks()[0];   // (Jad's list has 63 main cards until he trims it: the playable cut is a legal deck)
            jadId = DeckStore.NewId();
            halfId = DeckStore.NewId();
            store.Save(new SavedDeck { id = jadId, name = "My Jad", main = new List<string>(jad.main) });
            store.Save(new SavedDeck { id = halfId, name = "Half deck", main = jad.main.GetRange(0, 10) });
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

        private DeckBuilderModel Open(string id = null) => new DeckBuilderModel(store, id ?? jadId);

        private static string FirstCode(Func<PoolCard, bool> pick) => DeckCatalog.Pool.Select(d => new PoolCard(d)).First(pick).Code;

        // ---- search, chips and drop-downs (was: the pool view's search and filter tests) ----

        [Test]
        public void TheChipsNarrowTheKindAndAllBringsEverythingBack()
        {
            var pool = new CardPoolModel(DeckCatalog.Pool);
            int all = pool.Results.Count;
            pool.SetChip(PoolChip.Monsters);
            Assert.IsTrue(pool.Results.All(c => c.IsMonster));
            pool.SetChip(PoolChip.Spells);
            Assert.IsTrue(pool.Results.All(c => c.Frame == CardFrame.Spell));
            pool.SetChip(PoolChip.Traps);
            Assert.IsTrue(pool.Results.All(c => c.Frame == CardFrame.Trap));
            pool.SetChip(PoolChip.Fusion);
            Assert.IsTrue(pool.Results.Count > 0 && pool.Results.All(c => c.Frame == CardFrame.Fusion));
            pool.SetChip(PoolChip.All);
            Assert.AreEqual(all, pool.Results.Count);
            pool.SetChip(PoolChip.Spells);
            pool.Clear();
            Assert.AreEqual(PoolChip.All, pool.Chip, "Clear drops the chip too");
        }

        [Test]
        public void ADropDownKeepsExactlyOneOptionOrNone()
        {
            var pool = new CardPoolModel(DeckCatalog.Pool);
            pool.SetOnly(PoolFilter.Level, "4");
            Assert.IsTrue(pool.Results.All(c => c.Level == 4));
            pool.SetOnly(PoolFilter.Level, "5");
            Assert.IsTrue(pool.Results.All(c => c.Level == 5), "the old option is replaced, not added");
            Assert.AreEqual("5", pool.Only(PoolFilter.Level));
            pool.SetOnly(PoolFilter.Level, null);
            Assert.IsNull(pool.Only(PoolFilter.Level));
            Assert.AreEqual(pool.PoolSize, pool.Results.Count);
            pool.SetOnly(PoolFilter.Attribute, pool.Options(PoolFilter.Attribute)[0]);
            Assert.Greater(pool.Results.Count, 0);
            Assert.Less(pool.Results.Count, pool.PoolSize);
        }

        // ---- the deck (was: add, refuse, remove, clear, rename, autosave) ----

        [Test]
        public void TheFourthCopyIsRefusedWithItsReason()
        {
            var m = Open(halfId);
            string code = FirstCode(c => c.IsMonster && c.Frame != CardFrame.Fusion && m.Edit.Copies(c.Name) == 0);
            m.Select(code);
            for (int i = 0; i < 3; i++) Assert.AreEqual("", m.AddSelected());
            Assert.AreEqual(DeckEditModel.CopiesReason, m.AddSelected());
            Assert.AreEqual(3, m.Edit.Copies(DeckCatalog.NameOf(code)));
            Assert.AreEqual("In your deck: 3 of 3 copies", DeckBuilderModel.CopiesText(3));
            Assert.AreEqual("In deck x2", DeckBuilderModel.InDeckText(2));
            Assert.AreEqual("Not in deck", DeckBuilderModel.InDeckText(0));
        }

        [Test]
        public void AFusionMonsterGoesToTheExtraDeckAndHasItsOwnGroup()
        {
            var m = Open(halfId);
            string code = FirstCode(c => c.Frame == CardFrame.Fusion);
            m.Select(code);
            Assert.AreEqual("", m.AddSelected());
            Assert.AreEqual(1, m.Edit.ExtraCount);
            var header = m.Entries.First(e => e.IsHeader && e.Text.StartsWith("Extra deck"));
            Assert.AreEqual("Extra deck  1", header.Text);
            Assert.AreEqual(10, m.Edit.MainCount, "the main deck is untouched");
        }

        [Test]
        public void AFullMainDeckRefusesMainCardsButStillTakesFusionMonsters()
        {
            var m = Open();
            var spare = DeckCatalog.Pool.Select(d => new PoolCard(d)).Where(c => c.Frame != CardFrame.Fusion).ToList();
            foreach (var card in spare) { if (m.Edit.MainCount >= 60) break; m.Add(card.Code); }
            Assert.AreEqual(60, m.Edit.MainCount);
            var one = spare.First(c => m.Edit.Copies(c.Name) < 3);
            Assert.AreEqual(DeckEditModel.MainFullReason, m.Add(one.Code));
            Assert.AreEqual("", m.Add(FirstCode(c => c.Frame == CardFrame.Fusion)));
        }

        [Test]
        public void EveryChangeIsSavedAndTheStatusSaysSo()
        {
            var m = Open(halfId);
            m.Select(FirstCode(c => c.IsMonster && m.Edit.Copies(c.Name) == 0));
            m.AddSelected();
            Assert.AreEqual("Saved", m.SaveStatus);
            var reloaded = Open(halfId);
            Assert.AreEqual(11, reloaded.Edit.MainCount, "it is in the store");
        }

        // ---- the verdict (was: VALID / DRAFT) ----

        [Test]
        public void TheVerdictIsLegalForAGoodDeckAndGivesTheFirstProblemForADraft()
        {
            var good = Open();
            Assert.IsTrue(good.Legal);
            Assert.AreEqual("", good.Reason);
            var draft = Open(halfId);
            Assert.IsFalse(draft.Legal);
            StringAssert.Contains("minimum is 40", draft.Reason);
            draft.Select(FirstCode(c => c.IsMonster && draft.Edit.Copies(c.Name) == 0));
            draft.AddSelected();
            StringAssert.Contains("11", draft.Reason, "the verdict follows every change");
        }

        [Test]
        public void TheCountsSplitTheMainDeckByKind()
        {
            var m = Open();
            Assert.AreEqual(m.Edit.MainCount, m.Monsters + m.Spells + m.Traps);
            Assert.Greater(m.Monsters, 0);
        }

        // ---- undo (new: at most 50 steps) ----

        [Test]
        public void UndoTakesBackTheLastAddRemoveAndClearInOrder()
        {
            var m = Open(halfId);
            m.Select(FirstCode(c => c.IsMonster && m.Edit.Copies(c.Name) == 0));
            m.AddSelected();
            m.RemoveSelected();
            Assert.AreEqual(10, m.Edit.MainCount);
            Assert.AreEqual("", m.Undo());
            Assert.AreEqual(11, m.Edit.MainCount, "the remove is taken back");
            m.Clear();
            Assert.AreEqual(0, m.Edit.MainCount);
            Assert.AreEqual("", m.Undo());
            Assert.AreEqual(11, m.Edit.MainCount, "the clear is taken back");
            Assert.AreEqual("", m.Undo());
            Assert.AreEqual(10, m.Edit.MainCount);
            Assert.IsFalse(m.Edit.CanUndo);
            Assert.AreEqual("Nothing to undo.", m.Undo());
        }

        [Test]
        public void UndoIsSavedAndKeepsOnlyTheLast50Steps()
        {
            var m = Open(halfId);
            var distinct = DeckCatalog.Pool.Select(d => new PoolCard(d)).Where(c => c.Frame != CardFrame.Fusion && m.Edit.Copies(c.Name) == 0).Take(12).ToList();
            foreach (var card in distinct) for (int i = 0; i < 3; i++) m.Add(card.Code);   // 36 changes
            for (int i = 0; i < 20; i++) m.Remove(distinct[i % 12].Code);                   // 20 more
            Assert.AreEqual(10 + 36 - 20, m.Edit.MainCount);
            Assert.AreEqual(DeckEditModel.MaxUndo, m.Edit.UndoDepth);
            for (int i = 0; i < DeckEditModel.MaxUndo; i++) Assert.AreEqual("", m.Undo());
            Assert.AreEqual(10 + 6, m.Edit.MainCount, "the first 6 changes were forgotten, the rest taken back");
            Assert.AreEqual("Nothing to undo.", m.Undo());
            Assert.AreEqual(16, Open(halfId).Edit.MainCount, "undo saved the deck");
        }

        // ---- the decks (was: the deck list: new, duplicate, rename, delete, import, export) ----

        [Test]
        public void NewMakesAnEmptyDraftAndOpensIt()
        {
            var m = Open();
            Assert.AreEqual("", m.NewDeck());
            Assert.AreEqual(0, m.Edit.MainCount);
            Assert.IsFalse(m.Legal);
            StringAssert.StartsWith("New deck", m.Deck.name);
        }

        [Test]
        public void DuplicateMakesAnEditableCopy()
        {
            var m = Open(jadId);
            Assert.AreEqual("", m.DuplicateDeck());
            Assert.AreNotEqual(jadId, m.Deck.id);
            Assert.AreEqual(CardFactory.PlayableStarterDecks()[0].main.Count, m.Edit.MainCount);
        }

        [Test]
        public void RenameSavesAndAnEmptyNameSaysWhy()
        {
            var m = Open();
            Assert.AreEqual("", m.RenameDeck("Renamed"));
            Assert.AreEqual("Renamed", m.Deck.name);
            Assert.AreNotEqual("", m.RenameDeck("  "));
            Assert.AreEqual("Renamed", m.Deck.name);
        }

        [Test]
        public void DeleteRemovesTheDeckAndAnotherOpens()
        {
            var m = Open(halfId);
            Assert.AreEqual("", m.DeleteDeck());
            Assert.IsFalse(m.Decks.Decks.Any(d => d.id == halfId));
            Assert.AreNotEqual(halfId, m.Deck.id);
        }

        [Test]
        public void ACopiedCodeComesBackAsANewDeckAndBadTextSaysWhy()
        {
            var m = Open();
            string code = m.Export();
            int cards = m.Edit.MainCount, decks = m.Decks.Decks.Count;
            Assert.AreEqual("", m.Import(code));
            Assert.AreEqual(decks + 1, m.Decks.Decks.Count);
            Assert.AreEqual(cards, m.Edit.MainCount, "the same cards");
            Assert.AreNotEqual("", m.Import("this is not a deck"));
            Assert.AreEqual(decks + 1, m.Decks.Decks.Count, "a bad code changes nothing");
        }

        [Test]
        public void SwitchingTheDeckOpensItsOwnCardsAndSaveStatus()
        {
            var m = Open();
            int jadCards = m.Edit.MainCount;
            m.SwitchDeck(halfId);
            Assert.AreEqual(10, m.Edit.MainCount);
            m.SwitchDeck(jadId);
            Assert.AreEqual(jadCards, m.Edit.MainCount);
        }

        [Test]
        public void TheRevisionGrowsWithEveryChangeAViewRedrawsFor()
        {
            var m = Open(halfId);
            int before = m.Revision;
            m.Select(FirstCode(c => c.IsMonster));
            Assert.Greater(m.Revision, before);
            before = m.Revision;
            m.AddSelected();
            Assert.Greater(m.Revision, before);
        }


        // ---- unparked (Part 3) ----
        [Test]
        public void AddingACardPutsACopyInTheDeckAndTheGroupedListShowsIt()
        {
            var m = Open(halfId);
            string code = FirstCode(c => c.IsMonster && c.Frame != CardFrame.Fusion && m.Edit.Copies(c.Name) == 0);
            m.Select(code);
            Assert.AreEqual("", m.AddSelected());
            Assert.AreEqual(1, m.Edit.Copies(DeckCatalog.NameOf(code)));
            Assert.IsTrue(m.Entries.Any(e => !e.IsHeader && !e.IsVault && e.Code == code && e.Count == 1));
            Assert.AreEqual(m.Edit.MainCount, m.Entries.Where(e => !e.IsHeader && !e.IsVault).Sum(e => e.Count));
            Assert.AreEqual(2, m.Entries.Single(e => e.IsVault && e.Code == code).Count, "the vault offers the two copies left");
        }
        [Test]
        public void ARemovedCopyLeavesTheRowWhenTheLastGoes()
        {
            var m = Open(halfId);
            string code = m.Entries.First(e => !e.IsHeader && !e.IsVault).Code;
            m.Select(code);
            int copies = m.Edit.Copies(DeckCatalog.NameOf(code));
            for (int i = 0; i < copies; i++) Assert.AreEqual("", m.RemoveSelected());
            Assert.IsFalse(m.Entries.Any(e => !e.IsHeader && !e.IsVault && e.Code == code));
            Assert.AreEqual(3, m.Entries.Single(e => e.IsVault && e.Code == code).Count, "all three copies are back in the vault");
            Assert.AreEqual("This card is not in the deck.", m.RemoveSelected());
        }
        [Test]
        public void EveryInGameCardHasAPictureInThePlayerBuild()
        {
            // No sample card has art of its own: each shows its generated placeholder, which the player build finds in the CardLibrary.
            Assert.AreEqual(0, new CardPoolModel(DeckCatalog.Pool).WithoutPicture(card => CardPictures.Has(card.Data)).Count);
            foreach (var data in DeckCatalog.Pool)
                Assert.IsNotNull(CardLibrary.Sprite("placeholder:" + CardDatabase.Placeholder(data)), data.name + ": run DuelChaos > Build Card Library");
        }
        [Test]
        public void TheSearchReadsTheNameAndTheEffectTextAndIgnoresCase()
        {
            var pool = new CardPoolModel(DeckCatalog.Pool);
            pool.Search = "GRAVEYARD";
            var expected = DeckCatalog.Pool.Where(d => (d.name ?? "").IndexOf("graveyard", StringComparison.OrdinalIgnoreCase) >= 0 || (d.description ?? "").IndexOf("graveyard", StringComparison.OrdinalIgnoreCase) >= 0).Count();
            Assert.AreEqual(expected, pool.Results.Count);
            Assert.Greater(pool.Results.Count, 0);
            Assert.IsTrue(pool.Results.Any(c => c.Name.IndexOf("graveyard", StringComparison.OrdinalIgnoreCase) < 0), "a card found by its effect text only");
            var byText = DeckCatalog.Pool.First(d => !(d.name ?? "").ToLowerInvariant().Contains("destroy") && (d.description ?? "").ToLowerInvariant().Contains("destroy"));
            pool.Search = "destroy";
            Assert.IsTrue(pool.Results.Any(c => c.Code == byText.image_code));
            pool.Search = byText.name.ToUpperInvariant();
            Assert.IsTrue(pool.Results.Any(c => c.Code == byText.image_code), "still found by name");
        }

    }
}
