using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // An opponent draws cards because of this card: "Stone Golem" (FLIP: the opponent draws 3; both look at them and the Spells among them must
    // be discarded) and "Willow Totem" (when it inflicts damage, your opponent draws 2 cards). Settings: count, mode "discardSpells". 2v2: you pick which opponent.
    public class ForceDraw : IEffect
    {
        private readonly EffectSpec spec;
        public ForceDraw(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var chosen = new List<Seat>();
            var ask = EffectSides.ChooseSeats(engine, card, "opponent", opponent => opponent.Deck.Count > 0, $"{card}: choose the opponent who draws.", chosen);
            while (ask.MoveNext()) yield return ask.Current;
            if (chosen.Count == 0) yield break;
            var seat = chosen[0];
            var drawn = new List<Card>();
            for (int i = 0; i < spec.count && !engine.IsOver; i++)
            {
                if (seat.Deck.Count == 0) break;
                var top = seat.Deck[seat.Deck.Count - 1];
                engine.Draw(seat);
                drawn.Add(top);
            }
            if (spec.mode == "discardSpells")
                foreach (var c in drawn.Where(c => c.Zone == Zone.Hand && (c.Kind == CardKind.Spell || c.Kind == CardKind.QuickSpell)).ToList())
                    engine.MoveCard(c, Zone.Graveyard);
        }
    }
}
