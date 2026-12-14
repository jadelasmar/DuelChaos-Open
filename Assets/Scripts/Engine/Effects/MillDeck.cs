using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Stone Beacon" (FLIP): the top 5 cards of an opponent's Deck go to the Graveyard. Setting: count. 2v2: you pick which opponent.
    public class MillDeck : IEffect
    {
        private readonly EffectSpec spec;
        public MillDeck(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var chosen = new List<Seat>();
            var ask = EffectSides.ChooseSeats(engine, card, "opponent", opponent => opponent.Deck.Count > 0, $"{card}: choose the opponent whose Deck loses cards.", chosen);
            while (ask.MoveNext()) yield return ask.Current;
            if (chosen.Count == 0) yield break;
            var seat = chosen[0];
            for (int i = 0; i < spec.count && seat.Deck.Count > 0 && !engine.IsOver; i++)
                engine.SendFromDeckToGraveyard(seat.Deck[seat.Deck.Count - 1], card);
        }
    }
}
