using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Names every card of a duel by a number: seats in turn order, each Deck from top to bottom, taken BEFORE the engine starts (before the first shuffle), so every
    // machine that builds the same duel gives the same card the same number. This is how a command (DuelCommand) says which card it means, on the LAN and in a replay.
    public sealed class CardNumbers
    {
        private readonly List<Card> cards = new List<Card>();
        private readonly Dictionary<Card, int> numbers = new Dictionary<Card, int>();

        // Call before engine.Start().
        public CardNumbers(DuelEngine engine)
        {
            foreach (var seat in engine.TurnOrder)
                foreach (var card in seat.Deck)
                {
                    numbers[card] = cards.Count;
                    cards.Add(card);
                }
        }

        public int Count => cards.Count;
        public Card At(int number) => cards[number];
        public bool Knows(Card card) => numbers.ContainsKey(card);
        public int Of(Card card) => numbers[card];
    }
}
