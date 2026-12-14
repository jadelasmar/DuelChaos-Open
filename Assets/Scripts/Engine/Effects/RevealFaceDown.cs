using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Ember Harrier": all of the opponent's face-down cards are flipped face-up, you look at them, then they are returned to their original
    // positions. Their effects are not activated. Setting: side ("opponent"). The player presses OK while the cards are face-up.
    public class RevealFaceDown : IEffect
    {
        private readonly EffectSpec spec;
        public RevealFaceDown(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var hidden = EffectSides.Teams(engine, card, spec.side).SelectMany(team => team.Seats)
                .SelectMany(seat => seat.MonsterZones.Concat(seat.SpellTrapZones))
                .Where(c => c != null && !c.IsFaceUp && c != card).ToList();
            if (hidden.Count == 0) yield break;

            foreach (var c in hidden)
                engine.SetPosition(c, c.Kind == CardKind.Monster ? Position.FaceUpDefense : Position.FaceUpAttack, false);   // a monster lies face-up in Defense, a spell / trap just face-up; no FLIP effect starts

            var look = Prompt.ChooseOption(card.Seat, "The face-down cards are shown. Look at them, then press OK.", "OK");
            yield return look;

            foreach (var c in hidden)
                if (c.Zone == Zone.MonsterZone || c.Zone == Zone.SpellTrapZone)
                    engine.SetPosition(c, Position.FaceDownDefense);
        }
    }
}
