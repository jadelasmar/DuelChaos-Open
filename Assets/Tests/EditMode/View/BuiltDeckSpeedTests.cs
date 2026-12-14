using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The Spell and Trap speeds of the starter decks. The kind comes from the card data ("Spell (Quick-Play)", "Trap (Counter)"), never from a code list,
    // and the one Quick-Play Spell of the sample cards (S04 Clear Backrow) follows the Quick-Play rules: from the hand at once, Set it waits a whole turn.
    public class BuiltDeckSpeedTests
    {
        private static IEnumerable<Card> CardsOfTheStarterDecks() =>
            CardFactory.StarterDecks().SelectMany(d => d.main.Concat(d.extra)).Distinct().Select(CardFactory.FromCode);

        [Test]
        public void EveryCardOfTheStarterDecksHasABuiltEffectOrIsANormalMonster() =>
            Assert.IsEmpty(CardsOfTheStarterDecks().Where(c => !CardFactory.IsInGame(c)).Select(c => c.Name).ToArray());

        [Test]
        public void TheCounterTrapsAndQuickPlaySpellsOfTheStarterDecksAreExactlyThoseTheDataMarks()
        {
            var cards = CardsOfTheStarterDecks().ToList();
            string KindOf(Card c) => CardDatabase.Find(c.Code).stats.card_type;
            CollectionAssert.AreEqual(cards.Where(c => KindOf(c) == "Trap (Counter)").Select(c => c.Code).OrderBy(c => c).ToArray(),
                                      cards.Where(c => c.Kind == CardKind.CounterTrap).Select(c => c.Code).OrderBy(c => c).ToArray());
            CollectionAssert.AreEqual(new[] { "T01", "T04" }, cards.Where(c => c.Kind == CardKind.CounterTrap).Select(c => c.Code).OrderBy(c => c).ToArray());
            CollectionAssert.AreEqual(new[] { "S04" }, cards.Where(c => c.Kind == CardKind.QuickSpell).Select(c => c.Code).ToArray());
        }

        [Test]
        public void ClearBackrowIsAOneTimeQuickPlaySpellOfSpeedTwo()
        {
            var quick = CardFactory.FromCode("S04");
            Assert.AreEqual(CardKind.QuickSpell, quick.Kind);
            Assert.AreEqual(2, quick.Speed);
            Assert.IsFalse(quick.Continuous, "a one-time Spell, not Continuous");
            Assert.AreEqual(EffectStatus.Real, quick.EffectStatus);
        }

        // My duel with a foe's Set card on the field for Clear Backrow to destroy. Turn 1 is mine, turn 3 mine again.
        private static DuelEngine Duel(out Card quick)
        {
            quick = CardFactory.FromCode("S04");
            var mine = new List<Card> { quick };
            while (mine.Count < DuelEngine.MinDeckSize) mine.Add(new Card("Filler " + mine.Count));
            var theirs = new List<Card>();
            while (theirs.Count < DuelEngine.MinDeckSize) theirs.Add(new Card("Foe filler " + theirs.Count));
            var engine = new DuelEngine(new[] { new[] { mine }, new[] { theirs } }, 8000);
            engine.Start();
            engine.DebugPlace(CardFactory.FromCode("T03"), engine.Opponents(engine.ActiveSeat)[0], Zone.SpellTrapZone, Position.FaceDownDefense);
            return engine;
        }

        private static void EndTurnAndSkipTheHandLimit(DuelEngine engine)
        {
            engine.EndTurn();
            while (engine.PendingPrompt != null && engine.PendingPrompt.Text.StartsWith("Hand limit"))
                engine.AnswerCards(Enumerable.Range(0, engine.PendingPrompt.Min).ToArray());
        }

        private static void ToMyThirdTurn(DuelEngine engine)
        {
            EndTurnAndSkipTheHandLimit(engine);   // the foe's turn 2
            EndTurnAndSkipTheHandLimit(engine);   // my turn 3
            Assert.AreEqual(3, engine.TurnNumber);
        }

        [Test]
        public void FromTheHand_ClearBackrowIsPlayedAtOnce()
        {
            var engine = Duel(out var quick);
            engine.DebugPlace(quick, engine.ActiveSeat, Zone.Hand);
            ToMyThirdTurn(engine);
            Assert.IsNull(engine.CheckActivate(quick));
        }

        [Test]
        public void SetInAnEarlierTurn_ClearBackrowIsPlayed()
        {
            var engine = Duel(out var quick);
            engine.DebugPlace(quick, engine.ActiveSeat, Zone.SpellTrapZone, Position.FaceDownDefense);   // set on turn 0: an earlier turn
            ToMyThirdTurn(engine);
            Assert.IsNull(engine.CheckActivate(quick));
        }

        [Test]
        public void SetInThisVeryTurn_ClearBackrowWaitsAWholeTurn()
        {
            var engine = Duel(out var quick);
            engine.DebugPlace(quick, engine.ActiveSeat, Zone.Hand);
            ToMyThirdTurn(engine);
            Assert.IsNull(engine.CheckSet(quick), "it can be Set from the hand");
            engine.Set(quick);
            StringAssert.Contains("set this turn", engine.CheckActivate(quick));
            Assert.AreEqual(Zone.SpellTrapZone, quick.Zone);
        }
    }
}
