using System;
using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // The phase rules from Docs/rules.md ("Phase flow in DuelChaos").
    public class PhaseFlowTests
    {
        private static DuelEngine NewDuel() => OneVsOne(new Card[0], new Card[0]);

        // A duel already on turn 2 (Battle is allowed from the second turn on), in Main Phase 1.
        private static DuelEngine SecondTurn()
        {
            var engine = NewDuel();
            engine.EndTurn();
            return engine;
        }

        private static void AssertAllowed(DuelEngine engine, Phase target)
        {
            Assert.IsTrue(engine.CanGoToPhase(target, out var reason), $"{engine.CurrentPhase} -> {target} should be allowed, but: {reason}");
            Assert.IsNull(reason);
        }

        private static void AssertRefused(DuelEngine engine, Phase target, string reasonText)
        {
            Assert.IsFalse(engine.CanGoToPhase(target, out var reason), $"{engine.CurrentPhase} -> {target} should be refused");
            StringAssert.Contains(reasonText, reason);
            Assert.Throws<InvalidOperationException>(() => engine.GoToPhase(target));
        }

        // ---------- Draw and Standby run by themselves ----------

        [Test]
        public void TurnStartsInMain1_AfterDrawAndStandbyRanAutomatically()
        {
            var engine = NewDuel();

            Assert.AreEqual(Phase.Main1, engine.CurrentPhase);
            var phases = engine.Log.OfType<NewPhaseMessage>().Select(m => m.Phase).ToArray();
            CollectionAssert.AreEqual(new[] { Phase.Draw, Phase.Standby, Phase.Main1 }, phases);
        }

        [Test]
        public void EveryTurnSendsNewPhaseForDrawStandbyMain1()
        {
            var engine = NewDuel();
            engine.Log.Clear();
            engine.EndTurn();

            var phases = engine.Log.OfType<NewPhaseMessage>().Select(m => m.Phase).ToArray();
            CollectionAssert.AreEqual(new[] { Phase.End, Phase.Draw, Phase.Standby, Phase.Main1 }, phases);
        }

        [Test]
        public void LaterTurns_DrawOneCard()
        {
            var engine = SecondTurn();
            Assert.AreEqual(DuelEngine.OpeningHandSize + 1, engine.ActiveSeat.Hand.Count);
        }

        [Test]
        public void DrawAndStandby_CanNeverBeChosen()
        {
            var engine = SecondTurn();
            AssertRefused(engine, Phase.Draw, "runs automatically");
            AssertRefused(engine, Phase.Standby, "runs automatically");
        }

        // ---------- From Main 1 ----------

        [Test]
        public void Main1_CanGoToBattleOrEnd_ButNotMain2()
        {
            var engine = SecondTurn();
            AssertAllowed(engine, Phase.Battle);
            AssertAllowed(engine, Phase.End);
            AssertRefused(engine, Phase.Main2, "Main Phase 2 comes after the Battle Phase");
        }

        [Test]
        public void Main1_ToMain1_IsRefused()
        {
            AssertRefused(SecondTurn(), Phase.Main1, "already in");
        }

        // ---------- From Battle ----------

        [Test]
        public void Battle_CanGoToMain2OrEnd()
        {
            var engine = SecondTurn();
            engine.GoToPhase(Phase.Battle);
            AssertAllowed(engine, Phase.Main2);
            AssertAllowed(engine, Phase.End);
        }

        [Test]
        public void Battle_CannotGoBackToMain1_OrStayInBattle()
        {
            var engine = SecondTurn();
            engine.GoToPhase(Phase.Battle);
            AssertRefused(engine, Phase.Main1, "already over");
            AssertRefused(engine, Phase.Battle, "already in");
        }

        [Test]
        public void BattlePhase_CanBeEnteredWithNoMonsters()
        {
            var engine = SecondTurn();
            Assert.IsEmpty(engine.ActiveSeat.Monsters);

            engine.GoToPhase(Phase.Battle);

            Assert.AreEqual(Phase.Battle, engine.CurrentPhase);
        }

        // ---------- From Main 2 ----------

        [Test]
        public void Main2_CanOnlyGoToEnd()
        {
            var engine = SecondTurn();
            engine.GoToPhase(Phase.Battle);
            engine.GoToPhase(Phase.Main2);

            AssertAllowed(engine, Phase.End);
            AssertRefused(engine, Phase.Battle, "already over");
            AssertRefused(engine, Phase.Main1, "already over");
            AssertRefused(engine, Phase.Main2, "already in");
        }

        [Test]
        public void Main2_IsOnlyReachableThroughBattle()
        {
            var engine = SecondTurn();
            AssertRefused(engine, Phase.Main2, "after the Battle Phase");
            engine.GoToPhase(Phase.Battle);
            engine.GoToPhase(Phase.Main2);
            Assert.AreEqual(Phase.Main2, engine.CurrentPhase);
        }

        // ---------- First turn of the duel ----------

        [Test]
        public void FirstTurn_HasNoBattlePhase_AndSoNoMain2()
        {
            var engine = NewDuel();
            Assert.AreEqual(1, engine.TurnNumber);

            AssertRefused(engine, Phase.Battle, "No Battle Phase on the first turn");
            AssertRefused(engine, Phase.Main2, "first turn");
            AssertAllowed(engine, Phase.End);
        }

        [Test]
        public void SecondTurn_HasBattleAgain()
        {
            AssertAllowed(SecondTurn(), Phase.Battle);
        }

        // ---------- Ending the turn ----------

        [Test]
        public void GoingToEnd_PassesTheTurnToTheNextSeat()
        {
            var engine = SecondTurn();
            var seat = engine.ActiveSeat;

            engine.GoToPhase(Phase.End);

            Assert.AreNotEqual(seat, engine.ActiveSeat);
            Assert.AreEqual(3, engine.TurnNumber);
            Assert.AreEqual(Phase.Main1, engine.CurrentPhase);
        }

        [Test]
        public void EndTurn_WorksFromEveryMainOrBattlePhase()
        {
            foreach (var from in new[] { Phase.Main1, Phase.Battle, Phase.Main2 })
            {
                var engine = SecondTurn();
                GoTo(engine, from);
                int turn = engine.TurnNumber;
                engine.EndTurn();
                Assert.AreEqual(turn + 1, engine.TurnNumber, "EndTurn from " + from);
            }
        }

        [Test]
        public void GoToPhase_SendsOneNewPhaseMessage()
        {
            var engine = SecondTurn();
            engine.Log.Clear();
            engine.GoToPhase(Phase.Battle);

            var phases = engine.Log.OfType<NewPhaseMessage>().Select(m => m.Phase).ToArray();
            CollectionAssert.AreEqual(new[] { Phase.Battle }, phases);
        }

        // ---------- Nothing is allowed while the duel is over ----------

        [Test]
        public void NoPhaseChange_WhenDuelIsOver()
        {
            var engine = SecondTurn();
            engine.Surrender(engine.ActiveSeat.Team);

            AssertRefused(engine, Phase.Battle, "duel is over");
            AssertRefused(engine, Phase.End, "duel is over");
        }

        [Test]
        public void DrawingFromAnEmptyDeck_EndsTheDuelBeforeStandby()
        {
            var engine = NewDuel();
            var next = engine.TurnOrder[1];
            next.Deck.Clear();

            engine.EndTurn();

            Assert.IsTrue(engine.IsOver);
            Assert.AreEqual(engine.Teams[0], engine.Winner);
            Assert.AreNotEqual(Phase.Main1, engine.CurrentPhase);
        }
    }
}
