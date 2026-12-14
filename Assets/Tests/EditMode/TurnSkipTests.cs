using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // "Skip your next turn" (Jad, 2026-11-03): the whole turn passes without a single phase and the turn number still counts. No shipped card skips a turn; a test-only
    // Spell keeps the rule tested.
    public class TurnSkipTests
    {
        private class SkipYourNextTurn : IEffect
        {
            public string CheckActivate(DuelEngine engine, Card card) => null;

            public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
            {
                engine.SkipNextTurnOf(card.Seat);
                yield break;
            }
        }

        private static Card Skipper() => new Card("Turn Skipper", new SkipYourNextTurn(), CardKind.Spell);

        private static void Play(DuelEngine engine, Card skipper)
        {
            ToHand(engine, skipper);
            engine.Activate(skipper);
            while (engine.PendingPrompt != null) engine.Pass();
        }

        [Test]
        public void ASkippedTurn_HasNoPhaseAndNoDraw_AndTheTurnNumberStillCounts()
        {
            var skipper = Skipper();
            var engine = OneVsOne(new[] { skipper }, new Card[0]);
            var me = engine.Teams[0].Seats[0];
            var foe = engine.Teams[1].Seats[0];
            Play(engine, skipper);
            int hand = me.Hand.Count;

            EndTurn(engine);   // the opponent's turn 2
            Assert.AreEqual(2, engine.TurnNumber);
            EndTurn(engine);   // my turn 3 is skipped

            Assert.AreEqual(4, engine.TurnNumber, "the turn number still counts");
            Assert.AreSame(foe, engine.ActiveSeat);
            Assert.AreEqual(hand, me.Hand.Count, "a skipped turn has no Draw Phase");
            Assert.IsTrue(engine.Log.OfType<TurnSkippedMessage>().Any(m => m.TurnNumber == 3 && m.Seat == me));
            Assert.IsFalse(engine.Log.OfType<NewTurnMessage>().Any(m => m.TurnNumber == 3), "no turn of its own is announced");

            EndTurn(engine);   // my turn 5 is a normal one again
            Assert.AreEqual(5, engine.TurnNumber);
            Assert.AreSame(me, engine.ActiveSeat);
            Assert.AreEqual(hand + 1, me.Hand.Count, "it draws again");
        }

        [Test]
        public void In2v2_OnlyTheActivatorsOwnNextTurnIsSkipped_NotTheTeammates()
        {
            var skipper = Skipper();
            var engine = TwoVsTwo(new[] { skipper }, new Card[0], new Card[0], new Card[0]);
            var teammate = engine.Teams[0].Seats[1];
            Play(engine, skipper);

            NextTurn(engine);   // turn 2
            NextTurn(engine);   // turn 3: my teammate's turn is NOT skipped
            Assert.AreSame(teammate, engine.ActiveSeat);
            Assert.AreEqual(3, engine.TurnNumber);
            NextTurn(engine);   // turn 4
            NextTurn(engine);   // turn 5 (mine) is skipped: turn 6 is the next opponent's

            Assert.AreEqual(6, engine.TurnNumber);
            Assert.AreSame(engine.Teams[1].Seats[0], engine.ActiveSeat);
        }

        [Test]
        public void TwoSkipsBeforeTheTurn_SkipOnlyOneTurn()
        {
            var first = Skipper();
            var second = Skipper();
            var engine = OneVsOne(new[] { first, second }, new Card[0]);
            var me = engine.Teams[0].Seats[0];
            Play(engine, first);
            Play(engine, second);

            EndTurn(engine);   // the opponent's turn 2
            EndTurn(engine);   // my turn 3 is skipped
            Assert.AreEqual(4, engine.TurnNumber);
            EndTurn(engine);   // my turn 5 is NOT skipped

            Assert.AreEqual(5, engine.TurnNumber);
            Assert.AreSame(me, engine.ActiveSeat);
            Assert.AreEqual(1, engine.Log.OfType<TurnSkippedMessage>().Count());
        }
    }
}
