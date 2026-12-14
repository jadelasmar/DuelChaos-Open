using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Milestone 5: engine features the board UI needs (tribute prompt, position prompt, surrender, debug).
    public class UiSupportTests
    {
        [Test]
        public void NormalSummon_WithoutTributeList_AsksForTributes()
        {
            var small = new Card("Small");
            var big = new Card("Big", level: 5, attack: 2000);
            var engine = OneVsOne(new[] { small, big }, new Card[0]);
            ToHand(engine, small);
            ToHand(engine, big);
            GoTo(engine, Phase.Main1);
            engine.NormalSummon(small);
            NextTurn(engine);
            NextTurn(engine);

            Assert.IsNull(engine.CheckNormalSummon(big));
            engine.NormalSummon(big);

            var prompt = engine.PendingPrompt;
            Assert.AreEqual(PromptType.ChooseCards, prompt.Type);
            CollectionAssert.AreEqual(new[] { small }, prompt.Cards);
            engine.AnswerCards(0);

            Assert.AreEqual(Zone.MonsterZone, big.Zone);
            Assert.AreEqual(Zone.Graveyard, small.Zone);
        }

        [Test]
        public void SpellH_RevivesMonster_InChosenPosition()
        {
            var monster = new Card("Test Monster");
            var spell = new Card("Test Spell H", new ReviveMonster());
            var engine = OneVsOne(new[] { monster, spell }, new Card[0]);
            ToHand(engine, spell);
            GoTo(engine, Phase.Main1);
            StringAssert.Contains("graveyard", engine.CheckActivate(spell));

            engine.MoveCard(monster, Zone.Graveyard);
            engine.Activate(spell);
            engine.AnswerCards(0);

            Assert.AreEqual(PromptType.ChoosePosition, engine.PendingPrompt.Type);
            Assert.Throws<System.InvalidOperationException>(() => engine.AnswerPosition(Position.FaceDownDefense));
            engine.AnswerPosition(Position.FaceUpDefense);

            Assert.AreEqual(Zone.MonsterZone, monster.Zone);
            Assert.AreEqual(Position.FaceUpDefense, monster.Position);
        }

        [Test]
        public void Surrender_EndsDuel_OpponentWins()
        {
            var engine = OneVsOne(new Card[0], new Card[0]);
            engine.Surrender(engine.Teams[0]);

            Assert.IsTrue(engine.IsOver);
            Assert.AreEqual(engine.Teams[1], engine.Winner);
            Assert.IsInstanceOf<DuelEndMessage>(engine.Log[engine.Log.Count - 1]);
        }

        [Test]
        public void DebugTools_AddCard_SetLife_SkipPhase()
        {
            var engine = OneVsOne(new Card[0], new Card[0]);
            var seat = engine.ActiveSeat;
            var extra = new Card("Extra");

            engine.DebugAddToHand(seat, extra);
            Assert.Contains(extra, seat.Hand);

            engine.DebugSkipToPhase(Phase.Battle);
            Assert.AreEqual(Phase.Battle, engine.CurrentPhase);

            engine.DebugSetLifePoints(engine.Teams[1], 0);
            Assert.IsTrue(engine.IsOver);
            StringAssert.Contains("OVER", engine.DebugDescribe());
        }
    }
}
