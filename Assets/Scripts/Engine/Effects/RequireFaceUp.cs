using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "This card can only be activated when X is active on the field" (Quiet Wisp needs a face-up Cobalt Wisp). Setting: name. The card does nothing itself.
    public class RequireFaceUp : IEffect
    {
        private readonly EffectSpec spec;
        public RequireFaceUp(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            engine.TurnOrder.Any(seat => seat.FieldSpell != null && seat.FieldSpell.IsFaceUp && seat.FieldSpell.Name == spec.name) ? null : $"{card} needs a face-up {spec.name} on the field.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            yield break;
        }
    }
}
