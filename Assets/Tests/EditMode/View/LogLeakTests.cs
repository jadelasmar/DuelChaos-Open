using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using DuelChaos.Tests.Support;

namespace DuelChaos.View.Tests
{
    // The three hidden-information leaks that exist in a LAN game today: a log line or a toast must not name a card that the team reading it
    // may not see. The owner's team (in 2v2 the teammate too) still reads the name. LogText is pure, so a team's wording is a plain call: line.For(team).
    public class LogLeakTests
    {

        private static Card Monster(string name) => new Card(name, 4, 1500, 1000);
        private static Card Trap(string name) => new Card(name, new ContinuousOnly(), CardKind.Trap);
        private static List<Card> Deck(params Card[] special)
        {
            var deck = new List<Card>(special);
            while (deck.Count < DuelEngine.MinDeckSize) deck.Add(new Card("Filler " + deck.Count));
            return deck;
        }

        private static DuelEngine OneVsOne(Card[] mine = null, Card[] foes = null)
        {
            var engine = new DuelEngine(new[] { new[] { Deck(mine ?? new Card[0]) }, new[] { Deck(foes ?? new Card[0]) } }, 8000);
            engine.Start();
            return engine;
        }

        private static DuelEngine TwoVsTwo()
        {
            var engine = new DuelEngine(new[] { new[] { Deck(), Deck() }, new[] { Deck(), Deck() } }, 16000);
            engine.Start();
            return engine;
        }

        private static Seat Me(DuelEngine e) => e.Teams[0].Seats[0];
        private static Seat Foe(DuelEngine e) => e.Teams[1].Seats[0];
        private static string Name(Seat seat) => seat.Label;
        private static string Label(AffectKind kind, int amount) => kind.ToString().ToUpperInvariant();

        // The last CardMoved message that an action produced.
        private static CardMovedMessage LastMove(DuelEngine engine, Action action)
        {
            int before = engine.Log.Count;
            action();
            return engine.Log.Skip(before).OfType<CardMovedMessage>().Last();
        }

        private static void AssertNamedFor(LogLine line, Team team, string card) => StringAssert.Contains(card, line.For(team), $"team {team} may see {card}");
        private static void AssertNotNamedFor(LogLine line, Team team, string card) => StringAssert.DoesNotContain(card, line.For(team), $"team {team} must not read {card}");

        // ---------------------------------------------------------------- leak 1: the "could not be used" toast

        private static CardNotUsableMessage TrapCouldNotBeUsed(DuelEngine engine, Card trap)
        {
            var attacker = Monster("Attacker");
            engine.DebugPlace(attacker, Foe(engine), Zone.MonsterZone);
            engine.DebugPlace(trap, Me(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(Monster("Target"), Me(engine), Zone.MonsterZone);
            TestPhases.ToFoeBattle(engine);
            engine.Attack(attacker, Me(engine).Monsters.Single());
            return engine.Log.OfType<CardNotUsableMessage>().Single();
        }

        private static Card WaitingTrap() => HiddenInfoCards.NotReadyTrap("Waiting Trap");

        [Test]
        public void ANotUsableNote_NamesTheSetCardToItsOwnerOnly()
        {
            var engine = OneVsOne();
            var note = TrapCouldNotBeUsed(engine, WaitingTrap());
            var line = LogText.NotUsable(note);

            AssertNamedFor(line, engine.Teams[0], "Waiting Trap");
            StringAssert.Contains(HiddenInfoCards.NotReadyReason, line.For(engine.Teams[0]));
            Assert.AreEqual("", line.For(engine.Teams[1]), "the opponent gets no line: the reason alone would give the card away");
        }

        [Test]
        public void ANotUsableNote_In2v2_IsReadByTheOwnersTeamIncludingTheTeammate()
        {
            var engine = TwoVsTwo();
            var trap = WaitingTrap();
            engine.DebugPlace(trap, engine.Teams[0].Seats[1], Zone.SpellTrapZone, Position.FaceDownDefense);   // team 1's seat B
            var line = LogText.NotUsable(new CardNotUsableMessage(trap, HiddenInfoCards.NotReadyReason));

            AssertNamedFor(line, engine.Teams[0], "Waiting Trap");   // seat A of team 1 is the teammate
            Assert.AreEqual("", line.For(engine.Teams[1]));
        }

        [Test]
        public void TheNotUsableToast_GoesToTheOwnersMachineOrScreenOnly()
        {
            var one = OneVsOne();
            var owner = one.Teams[0];
            var foe = one.Teams[1];

            // LAN: the owner's own machine shows it at once; the opponent's machine never.
            Assert.AreEqual(LogText.ToastRoute.Now, LogText.NotUsableRoute(owner, owner, testLab: false, hotSeat: false));
            Assert.AreEqual(LogText.ToastRoute.Never, LogText.NotUsableRoute(owner, foe, testLab: false, hotSeat: false));
            // Hot-seat: one screen. While it faces the opponent the toast waits for the owner's team.
            Assert.AreEqual(LogText.ToastRoute.Now, LogText.NotUsableRoute(owner, owner, testLab: false, hotSeat: true));
            Assert.AreEqual(LogText.ToastRoute.WhenOwnerLooks, LogText.NotUsableRoute(owner, foe, testLab: false, hotSeat: true));
            // The test lab is one person's tool.
            Assert.AreEqual(LogText.ToastRoute.Now, LogText.NotUsableRoute(owner, foe, testLab: true, hotSeat: true));
        }

        // ---------------------------------------------------------------- leak 2: a face-down Special Summon

        [Test]
        public void AFaceDownSpecialSummon_IsNamedToItsOwnerOnly()
        {
            var engine = OneVsOne();
            var monster = Monster("Secret Dragon");
            var move = LastMove(engine, () => engine.DebugPlace(monster, Me(engine), Zone.MonsterZone, Position.FaceDownDefense));   // from the Deck, face-down: a Set monster
            var line = LogText.Move(move, engine, Name);

            AssertNamedFor(line, engine.Teams[0], "Secret Dragon");
            AssertNotNamedFor(line, engine.Teams[1], "Secret Dragon");
            StringAssert.Contains("face-down monster", line.For(engine.Teams[1]));
        }

        [Test]
        public void AFaceUpSpecialSummon_IsNamedToEverybody()
        {
            var engine = OneVsOne();
            var move = LastMove(engine, () => engine.DebugPlace(Monster("Open Dragon"), Me(engine), Zone.MonsterZone));
            var line = LogText.Move(move, engine, Name);

            AssertNamedFor(line, engine.Teams[0], "Open Dragon");
            AssertNamedFor(line, engine.Teams[1], "Open Dragon");
        }

        [Test]
        public void AFaceDownSummonFromAGraveyard_IsNamedToEverybody_BecauseEverybodyHasSeenTheCard()
        {
            var engine = OneVsOne();
            var monster = Monster("Fallen Dragon");
            engine.DebugPlace(monster, Me(engine), Zone.MonsterZone, Position.FaceDownDefense);
            engine.DebugMove(monster, Zone.Graveyard);   // (the card keeps its face-down position)
            var move = LastMove(engine, () => engine.DebugMove(monster, Zone.MonsterZone));
            Assert.AreEqual(Zone.Graveyard, move.From);
            AssertNamedFor(LogText.Move(move, engine, Name), engine.Teams[1], "Fallen Dragon");
        }

        [Test]
        public void AFaceDownSpecialSummon_In2v2_IsNamedToTheTeammateButNotToTheOpponents()
        {
            var engine = TwoVsTwo();
            var monster = Monster("Secret Dragon");
            var move = LastMove(engine, () => engine.DebugPlace(monster, engine.Teams[0].Seats[1], Zone.MonsterZone, Position.FaceDownDefense));
            var line = LogText.Move(move, engine, Name);

            AssertNamedFor(line, engine.Teams[0], "Secret Dragon");   // the teammate sees Set cards
            AssertNotNamedFor(line, engine.Teams[1], "Secret Dragon");
        }

        // ---------------------------------------------------------------- leak 3: a card back into the Deck

        [Test]
        public void ACardFromTheHandBackIntoTheDeck_IsNamedToItsOwnerOnly()
        {
            var engine = OneVsOne();
            var card = Monster("Hidden Hero");
            engine.DebugAddToHand(Me(engine), card);
            var move = LastMove(engine, () => engine.DebugMove(card, Zone.Deck));
            var line = LogText.Move(move, engine, Name);

            AssertNamedFor(line, engine.Teams[0], "Hidden Hero");
            AssertNotNamedFor(line, engine.Teams[1], "Hidden Hero");
            StringAssert.Contains("A card from the hand", line.For(engine.Teams[1]));
        }

        [Test]
        public void ASetCardBackIntoTheDeck_IsNamedToItsOwnerOnly()
        {
            var engine = OneVsOne();
            var trap = Trap("Hidden Trap");
            engine.DebugPlace(trap, Me(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            var move = LastMove(engine, () => engine.DebugMove(trap, Zone.Deck));
            var line = LogText.Move(move, engine, Name);

            AssertNamedFor(line, engine.Teams[0], "Hidden Trap");
            AssertNotNamedFor(line, engine.Teams[1], "Hidden Trap");
        }

        [Test]
        public void AFaceUpCardBackIntoTheDeck_IsNamedToEverybody()
        {
            var engine = OneVsOne();
            var trap = Trap("Open Trap");
            engine.DebugPlace(trap, Me(engine), Zone.SpellTrapZone);
            var move = LastMove(engine, () => engine.DebugMove(trap, Zone.Deck));
            AssertNamedFor(LogText.Move(move, engine, Name), engine.Teams[1], "Open Trap");
        }

        [Test]
        public void ACardFromTheHandBackIntoTheDeck_In2v2_IsNamedToTheTeammate()
        {
            var engine = TwoVsTwo();
            var card = Monster("Hidden Hero");
            engine.DebugAddToHand(engine.Teams[0].Seats[1], card);
            var move = LastMove(engine, () => engine.DebugMove(card, Zone.Deck));
            var line = LogText.Move(move, engine, Name);

            AssertNamedFor(line, engine.Teams[0], "Hidden Hero");
            AssertNotNamedFor(line, engine.Teams[1], "Hidden Hero");
        }

        [Test]
        public void AHandThatACardShowsToTheOpponent_IsNamedToThemToo()
        {
            var engine = OneVsOne();   // during each turn, the player whose turn it is shows their hand to the other team
            engine.DebugPlace(HiddenInfoCards.TurnPlayerReveal(), Me(engine), Zone.SpellTrapZone);
            var card = Monster("Shown Hero");
            engine.DebugAddToHand(Me(engine), card);
            Assert.AreSame(Me(engine), engine.ActiveSeat);
            var move = LastMove(engine, () => engine.DebugMove(card, Zone.Deck));

            AssertNamedFor(LogText.Move(move, engine, Name), engine.Teams[1], "Shown Hero");
        }

        // ---------------------------------------------------------------- the same mistake in four more lines the scan found

        [Test]
        public void ASetCard_IsNotNamedByThePositionLineEither()
        {
            var engine = OneVsOne();
            var trap = Trap("Hidden Trap");
            engine.DebugPlace(trap, Me(engine), Zone.SpellTrapZone, Position.FaceUpAttack);
            var line = LogText.PositionChange(new PositionChangedMessage(trap, Position.FaceDownDefense));

            AssertNamedFor(line, engine.Teams[0], "Hidden Trap");
            AssertNotNamedFor(line, engine.Teams[1], "Hidden Trap");
            AssertNamedFor(LogText.PositionChange(new PositionChangedMessage(trap, Position.FaceUpAttack)), engine.Teams[1], "Hidden Trap");   // turned up: public
        }

        [Test]
        public void AFaceDownMonsterThatIsAttacked_AndAFaceDownCardThatReturnsToTheHand_AndAnEffectOnAFaceDownCard_AreNotNamedToTheOpponent()
        {
            var engine = OneVsOne();
            var hidden = Monster("Hidden Wall");
            engine.DebugPlace(hidden, Me(engine), Zone.MonsterZone, Position.FaceDownDefense);
            var attacker = Monster("Open Attacker");
            engine.DebugPlace(attacker, Foe(engine), Zone.MonsterZone);

            var attack = LogText.Attack(new AttackMessage(attacker, hidden));
            AssertNamedFor(attack, engine.Teams[0], "Hidden Wall");
            AssertNotNamedFor(attack, engine.Teams[1], "Hidden Wall");
            AssertNamedFor(attack, engine.Teams[1], "Open Attacker");

            var affected = LogText.Affected(new CardAffectedMessage(attacker, hidden, AffectKind.Negated), Label);
            AssertNamedFor(affected, engine.Teams[0], "Hidden Wall");
            AssertNotNamedFor(affected, engine.Teams[1], "Hidden Wall");

            var back = LastMove(engine, () => engine.DebugMove(hidden, Zone.Hand));
            var line = LogText.Move(back, engine, Name);
            AssertNamedFor(line, engine.Teams[0], "Hidden Wall");
            AssertNotNamedFor(line, engine.Teams[1], "Hidden Wall");
        }

        private static class TestPhases
        {
            // Turn 1 is mine; the foe's turn 2 is the first with a Battle Phase in 1v1.
            public static void ToFoeBattle(DuelEngine engine)
            {
                engine.GoToPhase(Phase.End);
                while (engine.PendingPrompt != null && engine.PendingPrompt.Text.StartsWith("Hand limit"))
                    engine.AnswerCards(Enumerable.Range(0, engine.PendingPrompt.Min).ToArray());
                Assert.AreSame(Foe(engine), engine.ActiveSeat);
                engine.DebugSkipToPhase(Phase.Battle);
            }
        }
    }
}
