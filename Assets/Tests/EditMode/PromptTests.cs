using System;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Milestone 3: activating spells, prompts and answers, using the 4 placeholder spells.
    public class PromptTests
    {
        [Test]
        public void SpellA_TargetsMonster_AndDuelWaitsForAnswer()
        {
            var monster = new Card("Test Monster");
            var spell = new Card("Test Spell A", new DestroyOneMonster());
            var engine = OneVsOne(new[] { monster, spell }, new Card[0]);
            ToHand(engine, monster);
            ToHand(engine, spell);
            GoTo(engine, Phase.Main1);

            StringAssert.Contains("no monster", engine.CheckActivate(spell));
            engine.NormalSummon(monster);
            engine.Activate(spell);

            // The duel is paused on the prompt: nothing else is allowed.
            var prompt = engine.PendingPrompt;
            Assert.AreEqual(PromptType.ChooseCards, prompt.Type);
            CollectionAssert.AreEqual(new[] { monster }, prompt.Cards);
            Assert.Throws<InvalidOperationException>(() => engine.GoToPhase(Phase.End));
            Assert.Throws<InvalidOperationException>(() => engine.AnswerYesNo(true));   // wrong answer type

            engine.AnswerCards(0);

            Assert.IsNull(engine.PendingPrompt);
            Assert.AreEqual(Zone.Graveyard, monster.Zone);
            Assert.AreEqual(Zone.Graveyard, spell.Zone);   // spell goes to the graveyard after resolving
        }

        [TestCase(true, 7000, 2)]
        [TestCase(false, 8000, 1)]
        public void SpellB_YesNo_PayLifeToDrawMore(bool pay, int expectedLife, int expectedDraws)
        {
            var spell = new Card("Test Spell B", new DrawThenMaybePay());
            var engine = OneVsOne(new[] { spell }, new Card[0]);
            ToHand(engine, spell);
            GoTo(engine, Phase.Main1);
            var seat = engine.ActiveSeat;
            int handBefore = seat.Hand.Count;

            engine.Activate(spell);
            Assert.AreEqual(PromptType.YesNo, engine.PendingPrompt.Type);
            engine.AnswerYesNo(pay);

            Assert.AreEqual(expectedLife, seat.Team.LifePoints);
            Assert.AreEqual(handBefore - 1 + expectedDraws, seat.Hand.Count);   // -1: the spell left the hand
        }

        [Test]
        public void SpellC_ChooseOption()
        {
            var spell = new Card("Test Spell C", new HealOrBurn());
            var engine = OneVsOne(new[] { spell }, new Card[0]);
            ToHand(engine, spell);
            GoTo(engine, Phase.Main1);

            engine.Activate(spell);
            Assert.Throws<InvalidOperationException>(() => engine.AnswerOption(5));   // no such option
            engine.AnswerOption(1);

            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
        }

        [Test]
        public void SpellD_ChooseOneOfTopThree()
        {
            var spell = new Card("Test Spell D", new SearchTopThree());
            var engine = OneVsOne(new[] { spell }, new Card[0]);
            ToHand(engine, spell);
            GoTo(engine, Phase.Main1);
            var seat = engine.ActiveSeat;
            int graveBefore = seat.Graveyard.Count;

            engine.Activate(spell);
            var prompt = engine.PendingPrompt;
            Assert.AreEqual(3, prompt.Cards.Count);
            Assert.Throws<InvalidOperationException>(() => engine.AnswerCards(0, 1));   // only 1 allowed
            var picked = prompt.Cards[2];
            engine.AnswerCards(2);

            Assert.AreEqual(Zone.Hand, picked.Zone);
            Assert.AreEqual(graveBefore + 3, seat.Graveyard.Count);   // 2 other cards + the spell
        }

        [Test]
        public void Activate_WhyNotReasons()
        {
            var spell = new Card("Test Spell C", new HealOrBurn());
            var monster = new Card("Test Monster");
            var engine = OneVsOne(new[] { spell, monster }, new Card[0]);
            ToHand(engine, spell);
            ToHand(engine, monster);

            // The turn starts in Main Phase 1.
            StringAssert.Contains("no effect", engine.CheckActivate(monster));
            StringAssert.Contains("not a monster", engine.CheckNormalSummon(spell));
            GoTo(engine, Phase.Battle);
            StringAssert.Contains("Main Phase", engine.CheckActivate(spell));
        }
    }
}
