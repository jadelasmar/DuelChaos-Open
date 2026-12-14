using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Crimson Keeper": whenever your monster deals battle damage, one random card of the opponent's hand is picked and
    // discarded. A trigger of TriggerEvent.DamageInflicted. In 2v2 the owner picks the opponent each time the damage is inflicted (Jad, 2026-11-22: not when the Trap
    // is flipped); in 1v1 there is nobody to choose.
    public class DiscardRandom : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var chosen = new List<Seat>();
            var ask = EffectSides.ChooseSeats(engine, card, "opponent", opponent => opponent.Hand.Count > 0, $"{card}: choose the opponent who discards 1 card at random.", chosen);
            while (ask.MoveNext()) yield return ask.Current;
            var seat = chosen.FirstOrDefault();
            if (seat != null && seat.Hand.Count > 0)
                engine.DiscardByEffect(seat.Hand[engine.RandomNext(seat.Hand.Count)]);
            yield break;
        }
    }
}
