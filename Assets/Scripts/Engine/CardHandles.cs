using System;
using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Opaque names for the cards of one duel, for the wire between a server and its players. Unlike CardNumbers (the position in the unshuffled decks, which anyone who knows
    // the decks can work out), a handle is random: knowing a handle says nothing about the card, and knowing one card's handle says nothing about the next. The seed that makes
    // them stays on the authority and is never sent. Every card of the duel is named when the object is made (the Main and the Fusion Decks of every seat); a card that appears
    // later (a token, a card the test lab adds) is named the first time it is asked for.
    public sealed class CardHandles
    {
        private readonly Random random;
        private readonly Dictionary<Card, int> handles = new Dictionary<Card, int>();
        private readonly Dictionary<int, Card> cards = new Dictionary<int, Card>();

        // Call before engine.Start(), like CardNumbers.
        public CardHandles(DuelEngine engine, int seed)
        {
            random = new Random(seed);
            foreach (var seat in engine.TurnOrder)
            {
                foreach (var card in seat.Deck) HandleOf(card);
                foreach (var card in seat.ExtraDeck) HandleOf(card);
            }
        }

        public int Count => handles.Count;

        public int HandleOf(Card card)
        {
            if (handles.TryGetValue(card, out int known)) return known;
            int handle;
            do { handle = random.Next(1, int.MaxValue); } while (cards.ContainsKey(handle));
            handles[card] = handle;
            cards[handle] = card;
            return handle;
        }

        public bool Knows(int handle) => cards.ContainsKey(handle);

        // The card of a handle, or null for a handle that names nothing (a player who sends one has made a mistake or is lying).
        public Card CardOf(int handle) => cards.TryGetValue(handle, out var card) ? card : null;
    }
}
