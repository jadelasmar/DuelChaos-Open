using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.Engine.Tests
{
    // The test lab (a duel that starts with no cards at all) and its tools: destroy, remove and move a card.
    // Everything else works as in a normal duel, so these tests only cover what is different.
    public class TestLabTests
    {
        private static DuelEngine Lab()
        {
            var decks = new[] { new[] { new List<Card>() }, new[] { new List<Card>() } };
            var engine = new DuelEngine(decks, 8000, 1, 0, 0, testMode: true);
            engine.Start();
            return engine;
        }

        private static Card Monster(string name = "Fixture Monster") => new Card(name, 4, 1500, 1000);

        private static bool AnywhereInTheDuel(DuelEngine engine, Card card) =>
            engine.TurnOrder.Any(seat => seat.Hand.Contains(card) || seat.Deck.Contains(card) || seat.Graveyard.Contains(card)
                                         || seat.MonsterZones.Contains(card) || seat.SpellTrapZones.Contains(card));

        [Test]
        public void TestLab_StartsWithNoCards_AndNobodyDrawsOrLosesOrDiscards()
        {
            var engine = Lab();
            Assert.IsFalse(engine.IsOver);
            Assert.AreEqual(Phase.Main1, engine.CurrentPhase);
            Assert.IsTrue(engine.TurnOrder.All(seat => seat.Hand.Count == 0 && seat.Deck.Count == 0));

            var first = engine.ActiveSeat;
            for (int i = 0; i < 8; i++) engine.DebugAddToHand(first, Monster("Extra" + i));   // more than the hand limit of 6

            engine.EndTurn();

            Assert.IsNull(engine.PendingPrompt, "The test lab has no hand limit.");
            Assert.AreEqual(2, engine.TurnNumber);
            Assert.AreEqual(8, first.Hand.Count);
            Assert.AreEqual(0, engine.ActiveSeat.Hand.Count, "The next player draws nothing: the test lab never draws by itself.");
            Assert.IsFalse(engine.IsOver, "An empty deck must not lose the duel in the test lab.");
        }

        // The 2v2 test lab has full Decks and switches DrawsInTestMode on: the Draw Phase draws, still with empty hands at the start and no hand limit.
        [Test]
        public void TestLabWithDecks_WhenDrawsInTestModeIsOn_TheDrawPhaseDraws()
        {
            var decks = new[] { new[] { new List<Card> { Monster("A1"), Monster("A2") } }, new[] { new List<Card> { Monster("B1"), Monster("B2") } } };
            var engine = new DuelEngine(decks, 8000, 1, 0, 0, testMode: true) { DrawsInTestMode = true };
            engine.Start();
            Assert.IsTrue(engine.TurnOrder.All(seat => seat.Hand.Count == 0), "Empty hands at the start.");

            var second = engine.TurnOrder[1];
            engine.EndTurn();

            Assert.AreEqual(1, second.Hand.Count, "The next player drew one card.");
            Assert.AreEqual(1, second.Deck.Count);
            Assert.AreEqual(0, engine.TurnOrder[0].Hand.Count, "The first player's turn 1 had no draw.");
        }

        [Test]
        public void TestLab_DrawingFromAnEmptyDeck_DoesNothing()
        {
            var engine = Lab();
            engine.Draw(engine.ActiveSeat);   // a draw effect with no cards in the deck
            Assert.IsFalse(engine.IsOver);
            Assert.AreEqual(0, engine.ActiveSeat.Hand.Count);
        }

        [Test]
        public void TestLab_CardsPutInTheDeckAreDrawnByEffectsButNotByTheTurn()
        {
            var engine = Lab();
            var seat = engine.ActiveSeat;
            var top = Monster("Top of the deck");
            engine.DebugPlace(top, seat, Zone.Deck);

            engine.EndTurn(); engine.EndTurn();   // back to the same player: the turn did not draw
            Assert.AreEqual(Zone.Deck, top.Zone);

            engine.Draw(seat);   // an effect draws
            Assert.AreEqual(Zone.Hand, top.Zone);
        }

        // Mossy Wisp and Slate Beacon in the test lab: the turn draws nothing anyway, but the skipped draw is still used up and shown,
        // so the two cards can be tested there.
        [Test]
        public void TestLab_ASkippedDraw_IsStillUsedUpAndShown()
        {
            var engine = Lab();
            var foeTeam = engine.OpposingTeam(engine.ActiveSeat.Team);
            foeTeam.SkipNextDraw = true;

            engine.EndTurn();

            Assert.IsTrue(engine.Log.OfType<DrawSkippedMessage>().Any(m => m.Seat == engine.ActiveSeat), "The log says the player skips the draw.");
            Assert.IsFalse(foeTeam.SkipNextDraw, "Only the next Draw Phase is skipped.");
            engine.EndTurn(); engine.EndTurn();
            Assert.AreEqual(1, engine.Log.OfType<DrawSkippedMessage>().Count(), "No other turn says it.");
        }

        // CLEAR starts a new test in the same turn: the Normal Summon of the last test does not count.
        [Test]
        public void DebugClearTable_LetsTheNextTestNormalSummonAgain()
        {
            var engine = Lab();
            var seat = engine.ActiveSeat;
            var first = Monster("First");
            var second = Monster("Second");
            engine.DebugAddToHand(seat, first);
            engine.DebugAddToHand(seat, second);
            engine.NormalSummon(first);
            Assert.IsNotNull(engine.CheckNormalSummon(second), "One Normal Summon per turn.");

            engine.DebugClearTable();
            var third = Monster("Third");
            engine.DebugAddToHand(seat, third);

            Assert.IsNull(engine.CheckNormalSummon(third), "After CLEAR the next test may summon again.");
        }

        [Test]
        public void DebugDestroy_SendsAFieldCardToTheGraveyardAsDestroyed()
        {
            var engine = Lab();
            var monster = Monster();
            engine.DebugPlace(monster, engine.ActiveSeat, Zone.MonsterZone);
            var moves = new List<CardMovedMessage>();
            engine.MessageSent += message => { if (message is CardMovedMessage move) moves.Add(move); };

            engine.DebugDestroy(monster);

            Assert.AreEqual(Zone.Graveyard, monster.Zone);
            Assert.AreEqual(MoveCause.Destroyed, moves.Last(m => m.Card == monster).Cause);
            Assert.IsTrue(engine.ActiveSeat.Graveyard.Contains(monster));
        }

        [Test]
        public void DebugDestroy_OfAFaceDownOpponentCard_Works()
        {
            var engine = Lab();
            var foe = engine.OpposingTeam(engine.ActiveSeat.Team).Seats[0];
            var set = Monster("Set monster");
            engine.DebugPlace(set, foe, Zone.MonsterZone, Position.FaceDownDefense);

            engine.DebugDestroy(set);

            Assert.IsTrue(foe.Graveyard.Contains(set));
        }

        [Test]
        public void DebugRemove_TakesTheCardOutOfTheDuel_FromEveryZone()
        {
            var engine = Lab();
            var seat = engine.ActiveSeat;
            var onField = Monster("On the field");
            var inHand = Monster("In the hand");
            var inGrave = Monster("In the graveyard");
            var inDeck = Monster("In the deck");
            engine.DebugPlace(onField, seat, Zone.MonsterZone);
            engine.DebugAddToHand(seat, inHand);
            engine.DebugPlace(inGrave, seat, Zone.Graveyard);
            engine.DebugPlace(inDeck, seat, Zone.Deck);

            foreach (var card in new[] { onField, inHand, inGrave, inDeck })
            {
                engine.DebugRemove(card);
                Assert.IsFalse(AnywhereInTheDuel(engine, card), card.Name + " is still in the duel.");
            }
            Assert.IsFalse(engine.IsOver);
        }

        [Test]
        public void DebugMove_SendsACardToHandGraveyardOrDeck_AndNotAsDestroyed()
        {
            var engine = Lab();
            var seat = engine.ActiveSeat;
            var card = Monster();
            engine.DebugPlace(card, seat, Zone.MonsterZone);
            var moves = new List<CardMovedMessage>();
            engine.MessageSent += message => { if (message is CardMovedMessage move) moves.Add(move); };

            engine.DebugMove(card, Zone.Hand);
            Assert.AreEqual(Zone.Hand, card.Zone);
            engine.DebugMove(card, Zone.Graveyard);
            Assert.AreEqual(Zone.Graveyard, card.Zone);
            engine.DebugMove(card, Zone.Deck);
            Assert.AreEqual(Zone.Deck, card.Zone);

            Assert.IsTrue(moves.All(m => m.Cause == MoveCause.Other), "A test move is not a destruction.");
            Assert.AreEqual(1, seat.Deck.Count(c => c == card), "The card is in the deck once.");
        }

        [Test]
        public void DebugDestroy_OfAMonster_DestroysItsEquipCards()
        {
            var engine = Lab();
            var seat = engine.ActiveSeat;
            var monster = Monster();
            var equip = new Card("Fixture Equip", new ContinuousOnly(), CardKind.Spell);
            engine.DebugPlace(monster, seat, Zone.MonsterZone);
            engine.DebugPlace(equip, seat, Zone.SpellTrapZone);
            equip.EquippedTo = monster;
            monster.Equips.Add(equip);

            engine.DebugDestroy(monster);

            Assert.AreEqual(Zone.Graveyard, equip.Zone, "An Equip Card falls off with its monster, also when a tool removes the monster.");
        }
    }
}
