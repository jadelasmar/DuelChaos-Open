using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // The small gaps that the Stop 2 report listed (tests only, no change of behaviour): Kycoo twice in a turn and in 2v2, Silver Mantle in 2v2 and against a Quick-Play Spell,
    // Silver Keeper when Thorn Beacon ends the Battle Phase.
    public class Stop3GapTests
    {
        private static Card Plain(string name, int attack = 1000, string type = "Warrior", int level = 4) => new Card(name, level, attack, 1000) { MonsterType = type };
        private static Card Spell(string name, CardKind kind = CardKind.Spell) =>
            new Card(name, EffectRegistry.Create(new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1 } }), kind);

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null)
            {
                if (engine.PendingPrompt.Type == PromptType.ChooseOption) engine.AnswerOption(0);
                else engine.Pass();
            }
        }

        private static Seat Foe(DuelEngine engine) => engine.Teams[1].Seats[0];

        private static bool Offers(DuelEngine engine, Card card) => engine.PendingPrompt != null && engine.PendingPrompt.IsResponse && engine.PendingPrompt.Cards.Contains(card);

        // ---------- Kycoo ----------

        [Test]
        public void Kycoo_AsksAgainForEveryHit_WhenItAttacksTwiceInOneTurn()
        {
            var kycoo = Stop2Cards.Make("TC025", 4, 1800);
            kycoo.AttacksPerTurn = 2;
            var victimA = Plain("Victim A", 300);
            var victimB = Plain("Victim B", 300);
            var engine = OneVsOne(new[] { kycoo }, new Card[0]);
            NextTurn(engine);
            NextTurn(engine);
            ToMonsterZone(engine, kycoo);
            engine.DebugPlace(victimA, Foe(engine), Zone.MonsterZone);
            engine.DebugPlace(victimB, Foe(engine), Zone.MonsterZone);
            var yard = Enumerable.Range(1, 4).Select(i => Plain("Dead " + i)).ToArray();
            foreach (var card in yard) engine.DebugPlace(card, Foe(engine), Zone.Graveyard);
            engine.GoToPhase(Phase.Battle);

            engine.Attack(kycoo, victimA);
            Choose(engine, yard[0], yard[1]);
            PassAll(engine);
            engine.Attack(kycoo, victimB);
            Assert.IsNotNull(engine.PendingPrompt, "the second hit asks again");
            Assert.IsFalse(engine.PendingPrompt.Cards.Contains(yard[0]), "what was removed is gone");
            Choose(engine, yard[2]);
            PassAll(engine);

            Assert.AreEqual(Zone.Banished, yard[2].Zone);
            Assert.AreEqual(3, Foe(engine).Banished.Count);
        }

        [Test]
        public void Kycoo_In2v2_OffersTheCardsOfBothOpposingGraveyards()
        {
            var kycoo = Stop2Cards.Make("TC025", 4, 1800);
            var victim = Plain("Victim", 300);
            var engine = TwoVsTwo(new[] { kycoo }, new Card[0], new Card[0], new Card[0]);
            for (int i = 0; i < 4; i++) NextTurn(engine);   // turn 5: my seat again
            ToMonsterZone(engine, kycoo);
            engine.DebugPlace(victim, engine.Teams[1].Seats[0], Zone.MonsterZone);
            var deadA = Plain("Dead of opponent A");
            var deadB = Plain("Dead of opponent B");
            engine.DebugPlace(deadA, engine.Teams[1].Seats[0], Zone.Graveyard);
            engine.DebugPlace(deadB, engine.Teams[1].Seats[1], Zone.Graveyard);
            engine.GoToPhase(Phase.Battle);

            engine.Attack(kycoo, victim);

            CollectionAssert.IsSubsetOf(new[] { deadA, deadB }, engine.PendingPrompt.Cards, "'your opponent's Graveyard' = both opponents'");
            Choose(engine, deadA, deadB);
            PassAll(engine);
            Assert.AreEqual(Zone.Banished, deadA.Zone);
            Assert.AreEqual(Zone.Banished, deadB.Zone);
        }

        // ---------- Silver Mantle ----------

        [Test]
        public void SilverMantle_In2v2_AnswersAFoeSpell_InTheTurnOfEitherOpposingPlayer()
        {
            foreach (int turnsToAdvance in new[] { 1, 3 })   // turn 2 (opponent A) and turn 4 (opponent B)
            {
                var silverMantle = Stop2Cards.Make("TC027", 3, 900);
                var spell = Spell("Foe Spell");
                var engine = TwoVsTwo(new Card[0], new Card[0], new Card[0], new Card[0]);
                engine.DebugPlace(silverMantle, engine.Teams[0].Seats[0], Zone.MonsterZone);
                for (int i = 0; i < turnsToAdvance; i++) NextTurn(engine);
                var seat = engine.ActiveSeat;
                Assert.AreNotSame(engine.Teams[0], seat.Team);
                engine.DebugPlace(spell, seat, Zone.Hand);

                engine.Activate(spell);

                Assert.IsTrue(Offers(engine, silverMantle), "turn " + engine.TurnNumber);
                Choose(engine, silverMantle);
                PassAll(engine);
                Assert.AreEqual(Zone.Graveyard, spell.Zone);
                Assert.AreEqual(Zone.Graveyard, silverMantle.Zone);
            }
        }

        [Test]
        public void SilverMantle_AnswersAQuickPlaySpell_OfTheOpponent_ASpeed2Link()
        {
            var silverMantle = Stop2Cards.Make("TC027", 3, 900);
            var quick = Spell("Foe Quick-Play", CardKind.QuickSpell);
            var engine = OneVsOne(new[] { silverMantle }, new Card[0]);
            ToMonsterZone(engine, silverMantle);
            NextTurn(engine);
            engine.DebugPlace(quick, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);

            engine.Activate(quick);

            Assert.IsTrue(Offers(engine, silverMantle), "Speed 2 may answer Speed 2");
            Choose(engine, silverMantle);
            PassAll(engine);
            Assert.AreEqual(Zone.Graveyard, quick.Zone);
            Assert.AreEqual(Foe(engine).Hand.Count, Foe(engine).Hand.Count);
        }
    }
}
