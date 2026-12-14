using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;
using DuelChaos.Tests.Support;

namespace DuelChaos.Engine.Tests
{
    // Private looks (Docs/rules.md), on the test-only HiddenInfoCards. A look is a question for ONE seat (Prompt.IsLook): the card travels
    // only inside it; the log gets CardLookedAtMessage, which carries no card. A random look uses the duel's own random numbers, so every LAN machine picks the same card.
    public class LookTests
    {
        private static Card Monster(string name) => new Card(name, 4, 1000, 1000);
        private static Card Trap(string name) => new Card(name, new ContinuousOnly(), CardKind.Trap);

        private static Seat Me(DuelEngine e) => e.Teams[0].Seats[0];
        private static Seat Foe(DuelEngine e) => e.Teams[1].Seats[0];
        private static Seat T(DuelEngine e, int team, int seat) => e.Teams[team].Seats[seat];   // 2v2 turn order: 1A, 2A, 1B, 2B

        private static DuelEngine Duel(int seed = 0, bool tag = false)
        {
            var decks = tag ? new[] { new[] { MakeDeck(), MakeDeck() }, new[] { MakeDeck(), MakeDeck() } } : new[] { new[] { MakeDeck() }, new[] { MakeDeck() } };
            var engine = new DuelEngine(decks, tag ? 16000 : 8000, seed);
            engine.Start();
            return engine;
        }

        // Plays a look Spell from the hand and passes the chain until a question of the look itself is open.
        private static void Play(DuelEngine engine, Card spell)
        {
            engine.DebugPlace(spell, Me(engine), Zone.Hand);
            engine.Activate(spell);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();
        }

        private static void ChooseSeat(DuelEngine engine, Seat seat) => engine.AnswerOption(engine.PendingPrompt.Seats.ToList().IndexOf(seat));

        // What was put into the log from message number `since` on, and the open question.
        private static IEnumerable<string> Everything(DuelEngine engine, int since) =>
            engine.Log.Skip(since).Select(m => m.ToString()).Concat(engine.PendingPrompt != null ? new[] { engine.PendingPrompt.ToString() } : new string[0]);

        // ---------- a random card of a hand ----------

        [Test]
        public void AHandLook_ShowsOneRandomCardOfTheOpponentsHand_ToTheLookerAlone_AndLeavesTheHandAsItWas()
        {
            var engine = Duel();
            var handBefore = Foe(engine).Hand.ToList();

            Play(engine, HiddenInfoCards.HandLook());

            var look = engine.PendingPrompt;
            Assert.IsTrue(look.IsLook);
            Assert.AreSame(Me(engine), look.Seat, "only the looker is asked");
            Assert.AreEqual(1, look.Cards.Count);
            CollectionAssert.Contains(handBefore, look.Cards[0], "a card of the opponent's hand");
            engine.AnswerOption(0);

            Assert.IsNull(engine.PendingPrompt);
            CollectionAssert.AreEquivalent(handBefore, Foe(engine).Hand, "it was only looked at");
            var message = engine.Log.OfType<CardLookedAtMessage>().Single();
            Assert.AreSame(Me(engine), message.Looker);
            Assert.AreSame(Foe(engine), message.Owner);
            Assert.IsTrue(message.FromHand);
        }

        [Test]
        public void AHandLook_PicksTheCardAtRandom_ButTheSameOneOnEveryMachineWithTheSameSeed()
        {
            int Looked(int seed)
            {
                var engine = Duel(seed);
                Play(engine, HiddenInfoCards.HandLook());
                return Foe(engine).Hand.IndexOf(engine.PendingPrompt.Cards[0]);
            }
            var picks = Enumerable.Range(0, 24).Select(Looked).ToList();
            Assert.Greater(picks.Distinct().Count(), 2, "different seeds look at different cards: it is random");
            CollectionAssert.AreEqual(picks, Enumerable.Range(0, 24).Select(Looked).ToList(), "the same seed picks the same card: the LAN machines agree");
        }

        [Test]
        public void AHandLook_In2v2_LooksAtTheHandOfTheOpponentThePlayerPicks()
        {
            var engine = Duel(tag: true);

            Play(engine, HiddenInfoCards.HandLook());
            Assert.AreSame(Me(engine), engine.PendingPrompt.Seat);
            CollectionAssert.AreEquivalent(new[] { T(engine, 1, 0), T(engine, 1, 1) }, engine.PendingPrompt.Seats, "both opponents, never the teammate");
            ChooseSeat(engine, T(engine, 1, 1));

            Assert.IsTrue(engine.PendingPrompt.IsLook);
            CollectionAssert.Contains(T(engine, 1, 1).Hand, engine.PendingPrompt.Cards[0], "a card of 2B's hand");
        }

        // ---------- a face-down card ----------

        [Test]
        public void AFaceDownLook_OffersEveryFaceDownCardOfTheOpponent_AndNothingElse()
        {
            var engine = Duel();
            Card setMonster = Monster("Set monster"), setTrap = Trap("Set trap"), faceUpMonster = Monster("Face-up monster"), mine = Trap("My own Set trap");
            engine.DebugPlace(setMonster, Foe(engine), Zone.MonsterZone, Position.FaceDownDefense);
            engine.DebugPlace(setTrap, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(faceUpMonster, Foe(engine), Zone.MonsterZone);
            engine.DebugPlace(mine, Me(engine), Zone.SpellTrapZone, Position.FaceDownDefense);

            Play(engine, HiddenInfoCards.FaceDownLook());

            var pick = engine.PendingPrompt;
            Assert.AreEqual(PromptType.ChooseCards, pick.Type);
            Assert.AreSame(Me(engine), pick.Seat);
            Assert.AreEqual((0, 1), (pick.Min, pick.Max), "a \"may\": nothing has to be chosen");
            CollectionAssert.AreEquivalent(new[] { setMonster, setTrap }, pick.Cards, "the Set cards of the opponent, no face-up card, none of mine");
        }

        [Test]
        public void AFaceDownLook_ShowsTheChosenCardToTheLookerAlone_AndLeavesItFaceDown()
        {
            var engine = Duel();
            var setTrap = Trap("Hidden trap");
            engine.DebugPlace(setTrap, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            Play(engine, HiddenInfoCards.FaceDownLook());

            engine.AnswerCards(0);

            var look = engine.PendingPrompt;
            Assert.IsTrue(look.IsLook);
            Assert.AreSame(Me(engine), look.Seat);
            Assert.AreSame(setTrap, look.Cards[0]);
            engine.AnswerOption(0);
            Assert.IsFalse(setTrap.IsFaceUp, "it was only looked at");
            Assert.AreEqual(Zone.SpellTrapZone, setTrap.Zone);
            var message = engine.Log.OfType<CardLookedAtMessage>().Single();
            Assert.AreSame(Foe(engine), message.Owner);
            Assert.IsFalse(message.FromHand);
        }

        [Test]
        public void AFaceDownLook_ChoosingNothing_LooksAtNothing()
        {
            var engine = Duel();
            engine.DebugPlace(Trap("Hidden trap"), Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            Play(engine, HiddenInfoCards.FaceDownLook());

            engine.AnswerCards(new int[0]);

            Assert.IsNull(engine.PendingPrompt);
            Assert.IsFalse(engine.Log.OfType<CardLookedAtMessage>().Any());
        }

        [Test]
        public void AFaceDownLook_In2v2_OffersTheFaceDownCardsOfBothOpponents_NotTheTeammates()
        {
            var engine = Duel(tag: true);
            Card a = Trap("Trap of 2A"), b = Monster("Monster of 2B"), mate = Trap("Trap of 1B");
            engine.DebugPlace(a, T(engine, 1, 0), Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(b, T(engine, 1, 1), Zone.MonsterZone, Position.FaceDownDefense);
            engine.DebugPlace(mate, T(engine, 0, 1), Zone.SpellTrapZone, Position.FaceDownDefense);

            Play(engine, HiddenInfoCards.FaceDownLook());

            CollectionAssert.AreEquivalent(new[] { a, b }, engine.PendingPrompt.Cards);
        }

        // ---------- nothing leaks ----------

        [Test]
        public void ALook_NeverNamesTheCard_InTheLog_OrInAnyQuestion()
        {
            var engine = Duel();
            var secret = Trap("Secret Trap Name");
            engine.DebugPlace(secret, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            var handNames = Foe(engine).Hand.Select(c => c.Name).ToList();

            int since = engine.Log.Count;
            Play(engine, HiddenInfoCards.HandLook());
            Assert.IsTrue(engine.PendingPrompt.IsLook);
            Assert.Greater(Everything(engine, since).Count(), 1, "the test must see the look's own lines");
            foreach (string line in Everything(engine, since))
                foreach (string name in handNames) StringAssert.DoesNotContain(name, line, "a look must not name the card: " + line);
            engine.AnswerOption(0);

            since = engine.Log.Count;
            Play(engine, HiddenInfoCards.FaceDownLook());
            engine.AnswerCards(0);
            Assert.IsTrue(engine.PendingPrompt.IsLook);
            foreach (string line in Everything(engine, since)) StringAssert.DoesNotContain(secret.Name, line);
            engine.AnswerOption(0);
            foreach (string line in Everything(engine, since)) StringAssert.DoesNotContain(secret.Name, line);
        }

        [Test]
        public void TheLookMessage_CarriesNoCard()
        {
            var cardProperties = typeof(CardLookedAtMessage).GetProperties().Where(p => typeof(Card).IsAssignableFrom(p.PropertyType)).ToList();
            CollectionAssert.IsEmpty(cardProperties, "a message goes to every screen and every log: it may not hold the card");
        }

        [Test]
        public void ALook_IsAQuestionForTheLookerOnly_NoOtherSeatIsAsked()
        {
            var engine = Duel();
            Play(engine, HiddenInfoCards.HandLook());

            Assert.AreSame(Me(engine), engine.PendingPrompt.Seat);
            Assert.IsFalse(Prompt.ChooseOption(Me(engine), "plain question", "A", "B").IsLook, "an ordinary question is not a look");
        }

        // ---------- two machines (LAN lockstep: every machine runs the whole engine and only the answers travel) ----------

        private static DuelEngine Machine(int seed, out Card handLook, out Card faceDownLook)
        {
            var engine = Duel(seed);
            handLook = HiddenInfoCards.HandLook();
            faceDownLook = HiddenInfoCards.FaceDownLook();
            engine.DebugPlace(handLook, Me(engine), Zone.Hand);
            engine.DebugPlace(faceDownLook, Me(engine), Zone.Hand);
            engine.DebugPlace(Trap("Set trap"), Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            return engine;
        }

        // Everything the two machines must agree on: life points, every hand and zone in order, the question that waits, the log.
        private static string Signature(DuelEngine engine)
        {
            var text = new StringBuilder();
            foreach (var team in engine.Teams) text.Append(team.LifePoints).Append('|');
            foreach (var seat in engine.TurnOrder)
                text.Append(string.Join(",", seat.Hand.Select(c => c.Name))).Append(';').Append(string.Join(",", seat.Deck.Take(3).Select(c => c.Name))).Append('|');
            text.Append(engine.PendingPrompt?.ToString()).Append(engine.PendingPrompt?.Seat?.Label).Append('|');
            foreach (var message in engine.Log) text.Append(message).Append('\n');
            return text.ToString();
        }

        [Test]
        public void TwoMachinesFedTheSameAnswers_StayIdentical_ThroughARandomLookAndAFaceDownLook()
        {
            var a = Machine(11, out var handA, out var downA);
            var b = Machine(11, out var handB, out var downB);
            void Both(System.Action<DuelEngine> step)
            {
                step(a);
                step(b);
                Assert.AreEqual(Signature(a), Signature(b), "the machines drifted apart");
            }

            Both(e => e.Activate(e == a ? handA : handB));
            Both(e => { while (e.PendingPrompt != null && e.PendingPrompt.IsResponse) e.Pass(); });
            Assert.IsTrue(a.PendingPrompt.IsLook);
            Assert.AreSame(Me(a), a.PendingPrompt.Seat, "the looker is asked");
            Assert.AreSame(Me(b), b.PendingPrompt.Seat, "on every machine, so only that player's screen opens it");
            Assert.AreEqual(Foe(a).Hand.IndexOf(a.PendingPrompt.Cards[0]), Foe(b).Hand.IndexOf(b.PendingPrompt.Cards[0]), "the random card is the same card on both machines");
            Both(e => e.AnswerOption(0));
            Both(e => e.Activate(e == a ? downA : downB));
            Both(e => { while (e.PendingPrompt != null && e.PendingPrompt.IsResponse) e.Pass(); });
            Assert.AreEqual(PromptType.ChooseCards, a.PendingPrompt.Type);
            Both(e => e.AnswerCards(0));
            Assert.IsTrue(a.PendingPrompt.IsLook);
            Both(e => e.AnswerOption(0));
            Assert.AreEqual(2, a.Log.OfType<CardLookedAtMessage>().Count());
        }

        [Test]
        public void AnotherSeed_LooksAtAnotherCard_SoTheMachinesAgreeBecauseOfTheSeedNotByChance()
        {
            int Seen(int seed)
            {
                var e = Machine(seed, out var handLook, out _);
                e.Activate(handLook);
                while (e.PendingPrompt != null && e.PendingPrompt.IsResponse) e.Pass();
                return Foe(e).Hand.IndexOf(e.PendingPrompt.Cards[0]);
            }
            Assert.Greater(Enumerable.Range(0, 20).Select(Seen).Distinct().Count(), 2);
        }
    }
}
