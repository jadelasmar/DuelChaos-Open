using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Milestone 4: chains, speeds, set traps, negation, 2v2 response order.
    public class ChainTests
    {
        private static Card HealOrBurnSpell() => new Card("Test Spell C", new HealOrBurn());
        private static Card DamageTrap() => new Card("Test Trap E", new DamageOpponents(), CardKind.Trap);
        private static Card NegateCounter() => new Card("Test Counter F", new NegatePrevious(), CardKind.CounterTrap);

        [Test]
        public void Trap_MustBeSet_AndNotUsedTheTurnItWasSet()
        {
            var trap = DamageTrap();
            var engine = OneVsOne(new[] { trap }, new Card[0]);
            ToHand(engine, trap);
            GoTo(engine, Phase.Main1);

            StringAssert.Contains("must be set", engine.CheckActivate(trap));
            engine.Set(trap);
            Assert.IsFalse(trap.IsFaceUp);
            StringAssert.Contains("set this turn", engine.CheckActivate(trap));

            NextTurn(engine);
            NextTurn(engine);
            engine.Activate(trap);   // speed 2 can also open a chain on its own

            Assert.AreEqual(7700, engine.Teams[1].LifePoints);
            Assert.AreEqual(Zone.Graveyard, trap.Zone);
        }

        [Test]
        public void QuickSpell_WorksOutsideMainPhase_NormalSpellDoesNot()
        {
            var quick = new Card("Test Quick Spell G", new DrawOne(), CardKind.QuickSpell);
            var normal = HealOrBurnSpell();
            var engine = OneVsOne(new[] { quick, normal }, new Card[0]);
            ToHand(engine, quick);
            ToHand(engine, normal);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);   // turn 3, Team1, Battle Phase
            int handBefore = engine.ActiveSeat.Hand.Count;

            StringAssert.Contains("Main Phase", engine.CheckActivate(normal));
            engine.Activate(quick);

            Assert.AreEqual(handBefore, engine.ActiveSeat.Hand.Count);   // -1 quick spell, +1 drawn
            Assert.AreEqual(Zone.Graveyard, quick.Zone);
        }

        [Test]
        public void Chain_ResolvesLastInFirstOut()
        {
            var spell = HealOrBurnSpell();
            var trap = DamageTrap();
            var engine = OneVsOne(new[] { spell }, new[] { trap });
            ToHand(engine, spell);
            ToHand(engine, trap);

            NextTurn(engine);          // turn 2: Team2 sets the trap
            engine.Set(trap);
            NextTurn(engine);          // turn 3: Team1 activates the spell
            engine.Activate(spell);

            // Team2 gets the response window.
            var prompt = engine.PendingPrompt;
            Assert.AreEqual(engine.Teams[1].Seats[0], prompt.Seat);
            CollectionAssert.AreEqual(new[] { trap }, prompt.Cards);
            engine.AnswerCards(0);

            // Link 2 (trap) resolved first, now link 1 (spell) asks its question.
            Assert.AreEqual(7700, engine.Teams[0].LifePoints);
            Assert.AreEqual(PromptType.ChooseOption, engine.PendingPrompt.Type);
            engine.AnswerOption(0);    // Team1 gains 1000

            Assert.AreEqual(8700, engine.Teams[0].LifePoints);
            var solving = engine.Log.OfType<ChainSolvingMessage>().Select(m => m.Link.Number).ToArray();
            CollectionAssert.AreEqual(new[] { 2, 1 }, solving);
            Assert.IsInstanceOf<ChainEndMessage>(engine.Log.Last(m => !(m is CardMovedMessage)));
            Assert.AreEqual(0, engine.Chain.Count);
        }

        [Test]
        public void UsedTrap_StaysOnTheField_UntilTheWholeChainHasResolved()
        {
            var spell = HealOrBurnSpell();
            var trap = DamageTrap();
            var engine = OneVsOne(new[] { spell }, new[] { trap });
            ToHand(engine, spell);
            ToHand(engine, trap);
            NextTurn(engine);
            engine.Set(trap);
            NextTurn(engine);
            engine.Activate(spell);
            engine.AnswerCards(0);   // link 2: the trap

            Assert.AreEqual(7700, engine.Teams[0].LifePoints, "Link 2 has resolved...");
            Assert.AreEqual(Zone.SpellTrapZone, trap.Zone, "...but it stays on the field while link 1 still resolves (Docs/rules.md, Normal Spell).");
            engine.AnswerOption(0);

            Assert.AreEqual(Zone.Graveyard, trap.Zone, "The whole chain has resolved: both go to the Graveyard.");
            Assert.AreEqual(Zone.Graveyard, spell.Zone);
        }

        [Test]
        public void NormalSpell_CannotRespond_SoNoPromptIsAsked()
        {
            var spell = HealOrBurnSpell();
            var setSpell = HealOrBurnSpell();
            var engine = OneVsOne(new[] { spell }, new[] { setSpell });
            ToHand(engine, spell);
            ToHand(engine, setSpell);

            NextTurn(engine);
            engine.Set(setSpell);
            NextTurn(engine);
            engine.Activate(spell);

            // Team2's only card is speed 1: no response window, straight to the spell's own prompt.
            Assert.AreEqual(PromptType.ChooseOption, engine.PendingPrompt.Type);
            Assert.AreEqual(engine.Teams[0].Seats[0], engine.PendingPrompt.Seat);
        }

        [Test]
        public void CounterTrap_NegatesTheLinkBelow()
        {
            var spell = HealOrBurnSpell();
            var counter = NegateCounter();
            var trap = DamageTrap();
            var engine = OneVsOne(new[] { spell, counter }, new[] { trap });
            ToHand(engine, spell);
            ToHand(engine, counter);
            ToHand(engine, trap);

            GoTo(engine, Phase.Main1);
            engine.Set(counter);       // turn 1: Team1 sets the counter trap
            NextTurn(engine);
            engine.Set(trap);          // turn 2: Team2 sets the trap
            NextTurn(engine);
            StringAssert.Contains("nothing to negate", engine.CheckActivate(counter));
            engine.Activate(spell);    // link 1

            engine.AnswerCards(0);     // Team2 responds with the trap: link 2
            Assert.AreEqual(engine.Teams[0].Seats[0], engine.PendingPrompt.Seat);
            engine.AnswerCards(0);     // Team1 responds with the counter: link 3

            // Link 3 negates link 2, so Team1 takes no damage; link 1 still resolves.
            engine.AnswerOption(1);    // spell: 500 damage to Team2

            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
            Assert.AreEqual(Zone.Graveyard, trap.Zone);   // negated cards still go to the graveyard
        }

        // Docs/rules.md: after a link the other team answers first, with one question for both its players; then the teammate of
        // the player who added the link.
        [Test]
        public void TwoVsTwo_EachTeamAnswersWithOneQuestion()
        {
            var spell = HealOrBurnSpell();
            var trapA = DamageTrap();
            var trapB = DamageTrap();
            var decks = new[]
            {
                new[] { MakeDeck(spell), MakeDeck() },
                new[] { MakeDeck(trapA), MakeDeck(trapB) }
            };
            var engine = new DuelEngine(decks, 16000);
            engine.Start();
            ToHand(engine, spell);
            ToHand(engine, trapA);
            ToHand(engine, trapB);

            GoTo(engine, Phase.Main1);   // turn 1: Team1_A
            NextTurn(engine);            // turn 2: Team2_A
            engine.Set(trapA);
            NextTurn(engine);            // turn 3: Team1_B
            NextTurn(engine);            // turn 4: Team2_B
            engine.Set(trapB);
            NextTurn(engine);            // turn 5: Team1_A
            engine.Activate(spell);

            // Team 2 answers first, with ONE question that lists both of its traps.
            Assert.AreEqual("Team2_A", engine.PendingPrompt.Seat.ToString());
            CollectionAssert.AreEquivalent(new[] { trapA, trapB }, engine.PendingPrompt.Cards);
            engine.AnswerCards(engine.PendingPrompt.Cards.ToList().IndexOf(trapB));

            // Team2_B added a link: Team 1 has nothing, then Team2_B's teammate may still add its trap.
            Assert.AreEqual("Team2_A", engine.PendingPrompt.Seat.ToString());
            CollectionAssert.AreEqual(new[] { trapA }, engine.PendingPrompt.Cards);
        }
    }
}
