using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine.Tests
{
    // Shared helpers to build duels and move through turns in tests.
    public static class TestUtil
    {
        // A legal deck: the given special cards plus plain fillers up to 40.
        public static List<Card> MakeDeck(params Card[] special)
        {
            var deck = new List<Card>(special);
            while (deck.Count < DuelEngine.MinDeckSize)
                deck.Add(new Card("Filler " + deck.Count));
            return deck;
        }

        // Pull a specific card from its deck into its hand, so tests don't depend on the shuffle.
        public static void ToHand(DuelEngine engine, Card card) => engine.MoveCard(card, Zone.Hand);

        // Jump to a later phase of this turn, ignoring the phase rules (they have their own tests in PhaseFlowTests).
        public static void GoTo(DuelEngine engine, Phase phase) => engine.DebugSkipToPhase(phase);

        // End the turn; when the hand limit asks for a discard, discard the first cards (tests that do not care about the hand).
        public static void EndTurn(DuelEngine engine)
        {
            engine.EndTurn();
            while (engine.PendingPrompt != null)
            {
                if (engine.PendingPrompt.Text.StartsWith("Hand limit")) engine.AnswerCards(Enumerable.Range(0, engine.PendingPrompt.Min).ToArray());
                else if (engine.PendingPrompt.Text.Contains("to keep")) engine.AnswerYesNo(true);   // a "pay or destroy" upkeep (Slate Mantle): tests that do not care pay
                else break;
            }
        }

        // End this turn, then jump to the given phase of the next seat's turn (a turn starts in Main 1).
        public static void NextTurn(DuelEngine engine, Phase phase = Phase.Main1)
        {
            EndTurn(engine);
            GoTo(engine, phase);
        }

        // Put a card (from anywhere) straight onto the field, so effect tests do not depend on summon rules.
        public static void ToMonsterZone(DuelEngine engine, Card card, Position position = Position.FaceUpAttack)
        {
            card.Position = position;
            engine.MoveCard(card, Zone.MonsterZone);
        }

        public static void ToSpellTrapZone(DuelEngine engine, Card card, bool faceUp)
        {
            card.Position = faceUp ? Position.FaceUpAttack : Position.FaceDownDefense;
            engine.MoveCard(card, Zone.SpellTrapZone);
        }

        // A 2v2 duel: team 1 = seats A and B, team 2 = seats A and B. Cards are given per seat.
        public static DuelEngine TwoVsTwo(Card[] team1A, Card[] team1B, Card[] team2A, Card[] team2B)
        {
            var decks = new[] { new[] { MakeDeck(team1A), MakeDeck(team1B) }, new[] { MakeDeck(team2A), MakeDeck(team2B) } };
            var engine = new DuelEngine(decks, 16000);
            engine.Start();
            return engine;
        }

        public static DuelEngine OneVsOne(Card[] team1Cards, Card[] team2Cards)
        {
            var decks = new[] { new[] { MakeDeck(team1Cards) }, new[] { MakeDeck(team2Cards) } };
            var engine = new DuelEngine(decks, 8000);
            engine.Start();
            return engine;
        }
    }
}
