using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // A duel is built from per-seat card-code lists, and nothing but a valid deck can start one, whichever way the duel is asked for. The decks come from the LAN or
    // online start message (or a fake signed-in account); no deck is built into the game.
    public class DuelSetupTests
    {
        private TempDecks account;

        [SetUp] public void SetUp() => account = TempDecks.WithStarterDecks();
        [TearDown] public void TearDown() => account.Dispose();

        // A starter deck (index 1) is legal.
        private static DuelSetup Tampered(int seats, int main) =>
            new DuelSetup(Enumerable.Range(0, seats).Select(i => new SeatDeck { Id = "x", Name = "Tampered " + i, Main = SmokeDecks.Main().Take(main).ToList() }));

        [Test]
        public void FourSeatsAreLabelledByTheTurnOrder()
        {
            Assert.AreEqual("Player 1", DuelSetup.SeatLabel(2, 0));
            Assert.AreEqual("Player 2", DuelSetup.SeatLabel(2, 1));
            CollectionAssert.AreEqual(new[] { "1A", "2A", "1B", "2B" }, Enumerable.Range(0, 4).Select(i => DuelSetup.SeatLabel(4, i)));
        }

        [TestCase(DuelMode.Normal, 2)]
        [TestCase(DuelMode.Tag, 4)]
        public void TheEngineIsNeverBuiltFromASetupThatBreaksTheDeckRules(DuelMode mode, int seats)
        {
            var ex = Assert.Throws<DeckRefusedException>(() => DuelBuilder.MakeEngine(mode, Tampered(seats, 12), 1));
            StringAssert.Contains("minimum is 40", ex.Message);
        }

        [Test]
        public void TheEngineIsNeverBuiltWithoutASetupExceptForTheLabsWhichHaveNoDecksAtAll()
        {
            Assert.Throws<DeckRefusedException>(() => DuelBuilder.MakeEngine(DuelMode.Normal, null, 1));
            Assert.Throws<DeckRefusedException>(() => DuelBuilder.MakeEngine(DuelMode.Tag, null, 1));
            var lab = DuelBuilder.MakeEngine(DuelMode.Test, null, 1);
            Assert.AreEqual(0, lab.TurnOrder.Sum(s => s.Deck.Count), "the lab starts empty: nothing is a deck");
            var tagLab = DuelBuilder.MakeEngine(DuelMode.TagTest, null, 1);
            Assert.AreEqual(4, tagLab.TurnOrder.Count);
            Assert.AreEqual(0, tagLab.TurnOrder.Sum(s => s.Deck.Count + s.Hand.Count), "the 2v2 lab starts empty too: no deck file");
        }

        [Test]
        public void ASetupWithAnUnknownCardIsRefusedByTheEngineBuilderToo()
        {
            var bad = new DuelSetup(Enumerable.Range(0, 2).Select(i => new SeatDeck { Id = "x", Name = "Bad", Main = Enumerable.Repeat("ZZZ999", 40).ToList() }));
            var ex = Assert.Throws<DeckRefusedException>(() => DuelBuilder.MakeEngine(DuelMode.Normal, bad, 1));
            StringAssert.Contains("ZZZ999", ex.Message);
        }

        [Test]
        public void TryResolve_WithNoSetupTheDuelDoesNotStart()
        {
            Assert.IsFalse(DuelBuilder.TryResolve(DuelMode.Normal, null, out var setup, out string error));
            Assert.IsNull(setup);
            StringAssert.Contains("did not arrive", error);
            Assert.IsFalse(DuelBuilder.TryResolve(DuelMode.Tag, null, out _, out _));
        }

        [Test]
        public void TryResolve_TheLabsNeedNoDecks()
        {
            foreach (var mode in new[] { DuelMode.Test, DuelMode.TagTest })
            {
                Assert.IsTrue(DuelBuilder.TryResolve(mode, null, out var setup, out string error), error);
                Assert.IsNull(setup);
            }
        }

        // ---- the extra deck in a duel ----

        private static void Answer(DuelEngine engine)
        {
            for (int guard = 0; engine.PendingPrompt != null && guard < 50; guard++)
            {
                var prompt = engine.PendingPrompt;
                switch (prompt.Type)
                {
                    case PromptType.YesNo: engine.AnswerYesNo(false); break;
                    case PromptType.ChooseCards: engine.AnswerCards(Enumerable.Range(0, prompt.Min).ToArray()); break;
                    default: engine.AnswerOption(0); break;
                }
            }
        }


        // ---- unparked (Part 3) ----
        [Test]
        public void AnExtraCardWaitsInTheFusionDeckAndNeverInTheDrawPileTheHandOrTheField()
        {
            var setup = account.Setup(0, 1);   // Ground (two extra cards), Sky
            var engine = DuelBuilder.MakeEngine(DuelMode.Normal, setup, 7);
            engine.Start();
            var first = engine.TurnOrder[0];
            Assert.AreEqual(2, first.ExtraDeck.Count);
            Assert.IsTrue(first.ExtraDeck.All(c => c.IsFusionMonster && c.Zone == Zone.ExtraDeck));
            Assert.AreEqual(setup.Seats[0].Main.Count, first.Deck.Count + first.Hand.Count, "the main deck is all there is to draw from");
            Assert.IsFalse(first.Deck.Concat(first.Hand).Any(c => c.IsFusionMonster), "no extra card is drawn");
            for (int i = 0; i < 12; i++) { Answer(engine); engine.EndTurn(); Answer(engine); }
            Assert.IsFalse(first.Deck.Concat(first.Hand).Any(c => c.IsFusionMonster));
            Assert.AreEqual(2, first.ExtraDeck.Count);
        }
        [Test]
        public void EveryDeckOfADuelHasAtLeastFortyCards()
        {
            var engine = DuelBuilder.MakeEngine(DuelMode.Tag, account.Setup(0, 1, 2, 0), 1);
            Assert.IsTrue(engine.TurnOrder.All(s => s.Deck.Count >= DuelEngine.MinDeckSize));
            var small = Tampered(2, 39);
            Assert.Throws<DeckRefusedException>(() => DuelBuilder.MakeEngine(DuelMode.Normal, small, 1));
        }
        [Test]
        public void TheAccountsDecksMakeASetupWithTheirNamesAndCodes()
        {
            var setup = account.Setup(1, 2);   // Sky, Tide
            Assert.AreEqual(2, setup.Seats.Count);
            Assert.AreEqual("Sky", setup.Seats[0].Name);
            CollectionAssert.AreEqual(account.Decks[2].main, setup.MainCards(1).Select(c => c.Code));
        }
        [Test]
        public void TryResolve_ASetupIsCheckedAgainBeforeTheDuelStarts()
        {
            Assert.IsFalse(DuelBuilder.TryResolve(DuelMode.Normal, Tampered(2, 12), out var setup, out string error));
            Assert.IsNull(setup);
            StringAssert.Contains("minimum is 40", error);
            Assert.IsFalse(DuelBuilder.TryResolve(DuelMode.Normal, account.Setup(1, 2, 0, 1), out _, out error), "four seats for a 1v1");
            StringAssert.Contains("seats", error);
            Assert.IsTrue(DuelBuilder.TryResolve(DuelMode.Normal, account.Setup(1, 2), out setup, out error), error);
        }

    }
}
