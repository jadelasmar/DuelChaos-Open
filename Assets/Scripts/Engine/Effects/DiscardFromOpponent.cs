using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // The opponent discards cards from their hand. Settings: mode ("random" = a random card; "chosen" = they choose which), count (default 1).
    // "Iron Herald": random 1, then chosen 1 (two blocks on one card). Nothing happens when their hand is empty.
    // 2v2 (Jad, 2026-10-25): the activator picks ONE opponent for both blocks together: the card starts with a ChooseOpponentSeat block, which stores the
    // choice in Card.ChosenSeat. Without it (1v1) the only opposing seat is used.
    public class DiscardFromOpponent : IEffect
    {
        private readonly EffectSpec spec;
        public DiscardFromOpponent(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var seat = card.ChosenSeat ?? EffectSides.Seats(engine, card, "opponent").First();   // the opponent picked by ChooseOpponentSeat (2v2), else the only opposing seat
            int count = spec.count > 0 ? spec.count : 1;
            for (int i = 0; i < count && seat.Hand.Count > 0; i++)
            {
                if (spec.mode == "random")
                {
                    engine.DiscardByEffect(seat.Hand[engine.RandomNext(seat.Hand.Count)]);
                    continue;
                }
                var prompt = Prompt.ChooseCards(seat, "Choose a card from your hand to discard.", seat.Hand.ToList(), 1, 1);
                yield return prompt;
                engine.DiscardByEffect(prompt.ChosenCards[0]);
            }
        }
    }
}
