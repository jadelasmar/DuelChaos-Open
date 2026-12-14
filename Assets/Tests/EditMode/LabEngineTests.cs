using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // The engine side of the test lab's tools: "Turn face-up / face-down", "To Defense / To Attack" and CLEAR.
    public class LabEngineTests
    {
        [Test]
        public void DebugTurnCard_TurnsAMonster_WithoutStartingItsFlipEffect()
        {
            var effect = EffectRegistry.Create(new[] { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500, trigger = "flip" } });
            var flipper = new Card("Flipper");
            flipper.Triggers.Add(new CardTrigger(TriggerEvent.Flip, effect));
            var engine = OneVsOne(new[] { flipper }, new Card[0]);
            ToMonsterZone(engine, flipper, Position.FaceDownDefense);

            engine.DebugTurnCard(flipper, Position.FaceUpAttack);
            Assert.AreEqual(Position.FaceUpAttack, flipper.Position);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "The test lab only turns the card.");
            engine.DebugTurnCard(flipper, Position.FaceUpDefense);
            Assert.AreEqual(Position.FaceUpDefense, flipper.Position);
        }

        // The test lab's CLEAR button: every card leaves the table, for every player, so the next test starts empty.
        [Test]
        public void DebugClearTable_TakesEveryCardOffTheTable_AndForgetsTheTurnMarks()
        {
            var monster = new Card("Monster");
            var trap = new Card("Trap", new ContinuousOnly(), CardKind.Trap) { Continuous = true };
            var foeMonster = new Card("Foe monster");
            var engine = TwoVsTwo(new[] { monster, trap }, new Card[0], new[] { foeMonster }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToSpellTrapZone(engine, trap, faceUp: true);
            ToMonsterZone(engine, foeMonster);
            engine.MoveCard(engine.TurnOrder[2].Hand[0], Zone.Graveyard);
            engine.Teams[0].SkipNextDraw = true;
            engine.Teams[1].SummonLockTurn = engine.TurnNumber;

            engine.DebugClearTable();

            foreach (var seat in engine.TurnOrder)
            {
                Assert.IsTrue(seat.MonsterZones.All(c => c == null) && seat.SpellTrapZones.All(c => c == null) && seat.FieldZones.All(c => c == null), seat.Label + ": an empty field.");
                Assert.AreEqual(0, seat.Hand.Count + seat.Graveyard.Count + seat.Banished.Count + seat.Deck.Count, seat.Label + ": no card left anywhere.");
            }
            Assert.IsFalse(engine.Teams[0].SkipNextDraw, "Marks of the last test are forgotten.");
            Assert.AreEqual(0, engine.Teams[1].SummonLockTurn);
            Assert.IsNull(engine.PendingPrompt);
            Assert.IsFalse(engine.IsOver);
        }
    }
}
