using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;
using DuelChaos.Tests.Support;

namespace DuelChaos.Engine.Tests
{
    // Shown hands: the RevealHand trait in its three modes, on the test-only HiddenInfoCards (rulings in Docs/rules.md). The hand is shown by
    // DuelEngine.HandShownTo (a state of the duel, no message, no prompt).
    public class RevealHandTests
    {
        private static Card TrapNegator() => new Card("Trap Negator", 6, 2400, 1500) { NegatesTraps = true };

        private static Seat Me(DuelEngine e) => e.Teams[0].Seats[0];
        private static Seat Foe(DuelEngine e) => e.Teams[1].Seats[0];
        private static Seat T(DuelEngine e, int team, int seat) => e.Teams[team].Seats[seat];   // 2v2 turn order: 1A, 2A, 1B, 2B

        // Activates a Trap that is Set (no question is asked in 1v1).
        private static void ActivateSet(DuelEngine engine, Card card)
        {
            ToSpellTrapZone(engine, card, faceUp: false);
            engine.Activate(card);
            while (engine.PendingPrompt != null && engine.PendingPrompt.Type != PromptType.ChooseOption) engine.Pass();
        }

        // 2v2: answer the "choose the opponent" question with this player.
        private static void ChooseSeat(DuelEngine engine, Seat seat)
        {
            Assert.AreEqual(PromptType.ChooseOption, engine.PendingPrompt.Type, "the question that picks the opponent");
            Assert.IsNotNull(engine.PendingPrompt.Seats);
            engine.AnswerOption(engine.PendingPrompt.Seats.ToList().IndexOf(seat));
        }

        // ---------- "respect": the turn player's hand ----------

        [Test]
        public void TurnPlayerReveal_ShowsTheHandOfWhoseTurnItIs_ToTheOpponent_ForBothPlayers()
        {
            var reveal = HiddenInfoCards.TurnPlayerReveal();
            var engine = OneVsOne(new[] { reveal }, new Card[0]);
            ActivateSet(engine, reveal);
            Assert.AreEqual(Zone.SpellTrapZone, reveal.Zone);
            Assert.IsTrue(reveal.IsFaceUp, "a Continuous Trap stays face-up");

            Assert.IsTrue(engine.HandShownTo(Me(engine), Foe(engine)), "my turn: my hand is shown to the opponent");
            Assert.IsFalse(engine.HandShownTo(Foe(engine), Me(engine)), "my turn: the opponent's hand stays hidden");
            EndTurn(engine);
            Assert.IsTrue(engine.HandShownTo(Foe(engine), Me(engine)), "their turn: their hand is shown to me, whoever controls the card");
            Assert.IsFalse(engine.HandShownTo(Me(engine), Foe(engine)), "their turn: mine stays hidden");
        }

        [Test]
        public void TurnPlayerReveal_DoesNothing_WhileFaceDownOrNegatedOrGone()
        {
            var reveal = HiddenInfoCards.TurnPlayerReveal();
            var negator = TrapNegator();
            var engine = OneVsOne(new[] { reveal }, new[] { negator });
            ToSpellTrapZone(engine, reveal, faceUp: false);
            Assert.IsFalse(engine.HandShownTo(Me(engine), Foe(engine)), "Set: not shown");

            engine.Activate(reveal);
            Assert.IsTrue(engine.HandShownTo(Me(engine), Foe(engine)));

            ToMonsterZone(engine, negator);
            Assert.IsFalse(engine.HandShownTo(Me(engine), Foe(engine)), "Trap effects are negated");
            engine.MoveCard(negator, Zone.Graveyard);
            Assert.IsTrue(engine.HandShownTo(Me(engine), Foe(engine)));

            engine.MoveCard(reveal, Zone.Graveyard);
            Assert.IsFalse(engine.HandShownTo(Me(engine), Foe(engine)), "gone from the field: not shown");
        }

        [Test]
        public void TurnPlayerReveal_InTwoVsTwo_ShowsTheHandOfTheTurnPlayerToBothOpponents_AndNobodyElse()
        {
            var reveal = HiddenInfoCards.TurnPlayerReveal();
            var engine = TwoVsTwo(new[] { reveal }, new Card[0], new Card[0], new Card[0]);
            ActivateSet(engine, reveal);

            Assert.IsTrue(engine.HandShownTo(T(engine, 0, 0), T(engine, 1, 0)), "1A's turn: shown to 2A");
            Assert.IsTrue(engine.HandShownTo(T(engine, 0, 0), T(engine, 1, 1)), "1A's turn: shown to 2B");
            Assert.IsFalse(engine.HandShownTo(T(engine, 1, 0), T(engine, 0, 0)), "2A's hand: not in 1A's turn");
            Assert.IsFalse(engine.HandShownTo(T(engine, 0, 1), T(engine, 1, 0)), "1B's hand: it is not 1B's turn");
            EndTurn(engine);
            Assert.IsTrue(engine.HandShownTo(T(engine, 1, 0), T(engine, 0, 0)), "2A's turn: shown to 1A");
            Assert.IsTrue(engine.HandShownTo(T(engine, 1, 0), T(engine, 0, 1)), "2A's turn: shown to 1B");
            Assert.IsFalse(engine.HandShownTo(T(engine, 0, 0), T(engine, 1, 0)));
        }

        // ---------- "eye": one opponent's hand, to your team ----------

        [Test]
        public void OneWayReveal_In1v1_ShowsTheOpponentsHandToMe_AndMineStaysHidden()
        {
            var reveal = HiddenInfoCards.OneWayReveal();
            var engine = OneVsOne(new[] { reveal }, new Card[0]);
            ToSpellTrapZone(engine, reveal, faceUp: false);
            Assert.IsFalse(engine.HandShownTo(Foe(engine), Me(engine)), "Set: nothing is shown");

            engine.Activate(reveal);
            Assert.IsNull(engine.PendingPrompt, "1v1: nobody to choose");
            Assert.AreSame(Foe(engine), reveal.ChosenSeat);
            Assert.AreEqual(Zone.SpellTrapZone, reveal.Zone);
            Assert.IsTrue(engine.HandShownTo(Foe(engine), Me(engine)), "the opponent's hand is shown to me");
            Assert.IsFalse(engine.HandShownTo(Me(engine), Foe(engine)), "mine is not shown to the opponent");
            EndTurn(engine);
            Assert.IsTrue(engine.HandShownTo(Foe(engine), Me(engine)), "also in their turn");
        }

        [Test]
        public void OneWayReveal_In2v2_ShowsOnlyTheChosenOpponentsHand_ToTheWholeTeam_AndNeverChanges()
        {
            var reveal = HiddenInfoCards.OneWayReveal();
            var engine = TwoVsTwo(new[] { reveal }, new Card[0], new Card[0], new Card[0]);
            ToSpellTrapZone(engine, reveal, faceUp: false);
            engine.Activate(reveal);
            ChooseSeat(engine, T(engine, 1, 1));   // 2B shows their hand
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.IsTrue(engine.HandShownTo(T(engine, 1, 1), T(engine, 0, 0)), "2B's hand to 1A");
            Assert.IsTrue(engine.HandShownTo(T(engine, 1, 1), T(engine, 0, 1)), "2B's hand to 1B: teammates share what they see");
            Assert.IsFalse(engine.HandShownTo(T(engine, 1, 0), T(engine, 0, 0)), "2A's hand stays hidden");
            Assert.IsFalse(engine.HandShownTo(T(engine, 0, 0), T(engine, 1, 1)), "my hand is not shown to them");
            EndTurn(engine);
            EndTurn(engine);
            Assert.IsTrue(engine.HandShownTo(T(engine, 1, 1), T(engine, 0, 0)), "the pick is never changed");
        }

        // ---------- "bell": you and one opponent, to each other ----------

        [Test]
        public void MutualReveal_Summoned_ShowsBothHandsToEachOther()
        {
            var monster = HiddenInfoCards.MutualReveal();
            var engine = OneVsOne(new[] { monster }, new Card[0]);
            ToHand(engine, monster);
            Assert.IsFalse(engine.HandShownTo(Foe(engine), Me(engine)));

            engine.NormalSummon(monster);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreSame(Foe(engine), monster.ChosenSeat, "1v1: the only opponent, no question");
            Assert.IsTrue(engine.HandShownTo(Foe(engine), Me(engine)), "their hand to me");
            Assert.IsTrue(engine.HandShownTo(Me(engine), Foe(engine)), "mine to them");
        }

        [Test]
        public void MutualReveal_ShowsNothing_WhileFaceDown_UntilItIsFlipped()
        {
            var monster = HiddenInfoCards.MutualReveal();
            var engine = OneVsOne(new[] { monster }, new Card[0]);
            ToMonsterZone(engine, monster, Position.FaceDownDefense);
            Assert.IsFalse(engine.HandShownTo(Foe(engine), Me(engine)), "Set: not shown");
            Assert.IsFalse(engine.HandShownTo(Me(engine), Foe(engine)));

            engine.FlipSummon(monster);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.IsTrue(engine.HandShownTo(Foe(engine), Me(engine)));
            Assert.IsTrue(engine.HandShownTo(Me(engine), Foe(engine)));
        }

        [Test]
        public void MutualReveal_SpecialSummoned_ShowsTheHands_AndStopsWhenItLeavesTheField()
        {
            var monster = HiddenInfoCards.MutualReveal();
            var engine = OneVsOne(new[] { monster }, new Card[0]);
            engine.SpecialSummon(monster, Position.FaceUpAttack);
            engine.RunTriggersIfIdle();
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.IsTrue(engine.HandShownTo(Foe(engine), Me(engine)));

            engine.MoveCard(monster, Zone.Graveyard);
            Assert.IsFalse(engine.HandShownTo(Foe(engine), Me(engine)), "gone from the field");
            Assert.IsFalse(engine.HandShownTo(Me(engine), Foe(engine)));
            Assert.IsNull(monster.ChosenSeat, "the pick is cleared: it is made again the next time it comes face-up");
        }

        [Test]
        public void MutualReveal_In2v2_AsksOnceWhichOpponentShows_AndSharesWithTheTeam()
        {
            var monster = HiddenInfoCards.MutualReveal();
            var engine = TwoVsTwo(new[] { monster }, new Card[0], new Card[0], new Card[0]);
            ToHand(engine, monster);
            engine.NormalSummon(monster);
            Assert.AreSame(T(engine, 0, 0), engine.PendingPrompt.Seat, "the controller picks");
            ChooseSeat(engine, T(engine, 1, 1));   // 2B
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.IsTrue(engine.HandShownTo(T(engine, 1, 1), T(engine, 0, 0)), "2B's hand to 1A");
            Assert.IsTrue(engine.HandShownTo(T(engine, 1, 1), T(engine, 0, 1)), "2B's hand to 1B (the team)");
            Assert.IsTrue(engine.HandShownTo(T(engine, 0, 0), T(engine, 1, 1)), "1A's hand to 2B");
            Assert.IsTrue(engine.HandShownTo(T(engine, 0, 0), T(engine, 1, 0)), "1A's hand to 2A: it is shown to 2B, and teammates share what they see");
            Assert.IsFalse(engine.HandShownTo(T(engine, 1, 0), T(engine, 0, 0)), "2A's hand stays hidden");

            engine.SetPosition(monster, Position.FaceDownDefense);
            monster.TurnPlaced = 0;   // (placed in an earlier turn, so it may be flipped)
            engine.FlipSummon(monster);
            Assert.IsNull(engine.PendingPrompt, "turned down and up again: no second question");
            Assert.IsTrue(engine.HandShownTo(T(engine, 1, 1), T(engine, 0, 0)));
        }

        [Test]
        public void MutualReveal_In2v2_AsksAgain_WhenItComesBackAfterLeavingTheField()
        {
            var monster = HiddenInfoCards.MutualReveal();
            var engine = TwoVsTwo(new[] { monster }, new Card[0], new Card[0], new Card[0]);
            ToHand(engine, monster);
            engine.NormalSummon(monster);
            ChooseSeat(engine, T(engine, 1, 1));
            while (engine.PendingPrompt != null) engine.Pass();
            engine.MoveCard(monster, Zone.Graveyard);

            engine.SpecialSummon(monster, Position.FaceUpAttack);
            engine.RunTriggersIfIdle();

            Assert.IsNotNull(engine.PendingPrompt, "a new pick");
            ChooseSeat(engine, T(engine, 1, 0));
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.IsTrue(engine.HandShownTo(T(engine, 1, 0), T(engine, 0, 0)));
            Assert.IsFalse(engine.HandShownTo(T(engine, 1, 1), T(engine, 0, 0)));
        }
    }
}
