using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Look at an opponent's hand and pick 1 card from it: "Thorn Warden" (pay 1000 Life Points, discard the card; the cost is the setting costLife) and "Ashen Wisp"
    // (return the card to its owner's Deck, then shuffle that Deck: mode "toDeck"). 2v2: you pick which opponent's hand you look at.
    public class LookAtHand : IEffect
    {
        private readonly EffectSpec spec;
        public LookAtHand(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            engine.Opponents(card.Seat).Any(seat => seat.Hand.Count > 0) ? null : "The opponents have no cards in their hands.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var chosen = new List<Seat>();
            var ask = EffectSides.ChooseSeats(engine, card, "opponent", opponent => opponent.Hand.Count > 0, $"{card}: choose the opponent whose hand you look at.", chosen);
            while (ask.MoveNext()) yield return ask.Current;
            if (chosen.Count == 0) yield break;
            var seat = chosen[0];
            var pick = Prompt.ChooseCards(card.Seat, $"{seat.Label}'s hand: choose a card.", seat.Hand.ToList(), 1, 1);
            yield return pick;
            var picked = pick.ChosenCards[0];
            if (picked.Zone != Zone.Hand) yield break;
            if (spec.mode == "toDeck") { engine.MoveCard(picked, Zone.Deck); engine.ShuffleDeck(seat); }
            else engine.DiscardByEffect(picked);
        }
    }
}
