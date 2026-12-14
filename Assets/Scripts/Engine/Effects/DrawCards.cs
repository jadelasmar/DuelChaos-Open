using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Draw cards. Settings: side ("you" = the card's owner, "all" = every seat), amount (cards drawn), discard (cards then discarded
    // from the hand, chosen by the owner). A Deck that runs out ends the duel as always.
    public class DrawCards : IEffect
    {
        private readonly EffectSpec spec;
        public DrawCards(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (spec.optional)   // "You can draw" (Hollow Warden)
            {
                var ask = Prompt.YesNo(card.Seat, $"{card}: draw {spec.amount} card(s)?");
                yield return ask;
                if (!ask.Yes) yield break;
            }
            foreach (var seat in EffectSides.Seats(engine, card, spec.side))
                engine.DrawMany(seat, spec.amount);

            if (spec.discard > 0 && !engine.IsOver)
            {
                var seat = card.Seat;
                int number = Math.Min(spec.discard, seat.Hand.Count);
                var prompt = Prompt.ChooseCards(seat, $"Discard {number} card(s).", seat.Hand.ToList(), number, number);
                yield return prompt;
                foreach (var chosen in prompt.ChosenCards)
                    engine.DiscardByEffect(chosen);
            }
        }
    }
}
