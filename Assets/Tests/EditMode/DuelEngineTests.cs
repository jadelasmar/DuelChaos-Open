using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace DuelChaos.Engine.Tests
{
    public class DuelEngineTests
    {
        // A deck of plain placeholder cards: "Card 1", "Card 2", ...
        private static List<Card> MakeDeck(int size = DuelEngine.MinDeckSize)
        {
            var deck = new List<Card>();
            for (int i = 1; i <= size; i++)
                deck.Add(new Card("Card " + i));
            return deck;
        }

        private static DuelEngine MakeOneVsOne()
        {
            var decks = new[] { new[] { MakeDeck() }, new[] { MakeDeck() } };
            return new DuelEngine(decks, 8000);
        }

        [Test]
        public void Start_DealsOpeningHands_AndFirstSeatSkipsDraw()
        {
            var engine = MakeOneVsOne();
            engine.Start();

            Assert.AreEqual(1, engine.TurnNumber);
            Assert.AreEqual(Phase.Main1, engine.CurrentPhase);   // Draw and Standby already ran by themselves
            foreach (var seat in engine.TurnOrder)
                Assert.AreEqual(DuelEngine.OpeningHandSize, seat.Hand.Count);
        }

        [Test]
        public void FullDuel_EndsByDeckOut()
        {
            var engine = MakeOneVsOne();
            engine.Start();

            int safety = 10000;   // stops the test instead of hanging if the loop never ends
            while (!engine.IsOver && safety-- > 0)
                TestUtil.EndTurn(engine);

            // Team1 went first and skipped one draw, so Team2 runs out of cards first.
            Assert.IsTrue(engine.IsOver);
            Assert.AreEqual(engine.Teams[0], engine.Winner);
            var end = (DuelEndMessage)engine.Log[engine.Log.Count - 1];
            Assert.AreEqual(EndReason.DeckOut, end.Reason);
            Assert.Throws<InvalidOperationException>(() => engine.EndTurn());
        }

        [Test]
        public void LifePointsZero_OpposingTeamWins()
        {
            var engine = MakeOneVsOne();
            engine.Start();

            engine.ChangeLifePoints(engine.Teams[1], -9000);   // more than 8000: LP stops at 0

            Assert.AreEqual(0, engine.Teams[1].LifePoints);
            Assert.IsTrue(engine.IsOver);
            Assert.AreEqual(engine.Teams[0], engine.Winner);
        }

        [Test]
        public void SmallDeck_IsRejected()
        {
            var decks = new[] { new[] { MakeDeck(39) }, new[] { MakeDeck() } };
            Assert.Throws<ArgumentException>(() => new DuelEngine(decks, 8000));
        }

        [Test]
        public void TwoVsTwo_TurnOrderAlternatesTeams()
        {
            var decks = new[] { new[] { MakeDeck(), MakeDeck() }, new[] { MakeDeck(), MakeDeck() } };
            var engine = new DuelEngine(decks, 16000);

            var names = engine.TurnOrder.ConvertAll(seat => seat.ToString());
            CollectionAssert.AreEqual(new[] { "Team1_A", "Team2_A", "Team1_B", "Team2_B" }, names);
        }
    }
}
