using System;
using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Placeholder "Test Spell D": look at the top 3 cards of your deck, add 1 to your hand,
    // send the rest to the graveyard.
    public class SearchTopThree : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) =>
            card.Seat.Deck.Count > 0 ? null : "Your deck is empty.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var deck = card.Seat.Deck;
            int count = Math.Min(3, deck.Count);
            var topCards = deck.GetRange(deck.Count - count, count);   // top of the deck = end of the list

            var prompt = Prompt.ChooseCards(card.Seat, "Choose a card to add to your hand.", topCards, 1, 1);
            yield return prompt;

            var chosen = prompt.ChosenCards[0];
            engine.MoveCard(chosen, Zone.Hand);
            foreach (var other in topCards)
                if (other != chosen)
                    engine.MoveCard(other, Zone.Graveyard);
        }
    }
}
