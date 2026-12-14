using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Gilded Warden": the players discard their whole hands and draw as many cards as they discarded (turn seat first).
    // Setting amount: they draw that many cards instead (Gilded Beacon: "draw 5 cards"). The cards drawn by one effect count as ONE draw (Cobalt Harrier).
    // 2v2: "both players" = all four players (Jad, 2026-10-21, rulebook 12 item 25).
    public class RefreshHands : IEffect
    {
        private readonly EffectSpec spec;
        public RefreshHands(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var seats = new List<Seat>();
            var ask = EffectSides.ChooseSeats(engine, card, spec.side, opponent => opponent.Hand.Count > 0,
                $"{card}: choose the opponent who discards their hand and draws.", seats);
            while (ask.MoveNext()) yield return ask.Current;
            var counts = new Dictionary<Seat, int>();
            foreach (var seat in seats)
            {
                counts[seat] = seat.Hand.Count;
                foreach (var discarded in seat.Hand.ToList())
                    engine.DiscardByEffect(discarded);
            }
            foreach (var seat in seats)
                engine.DrawMany(seat, spec.amount > 0 ? spec.amount : counts[seat]);
            yield break;
        }
    }
}
