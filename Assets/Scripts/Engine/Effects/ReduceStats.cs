using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // The monster that destroyed this card in battle loses ATK and DEF while it stays on the field ("Velvet Keeper": 500). Setting: amount.
    public class ReduceStats : IEffect
    {
        private readonly EffectSpec spec;
        public ReduceStats(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var killer = card.TriggerOther;
            if (killer != null && killer.Zone == Zone.MonsterZone)   // a killer that is gone (both destroyed) loses nothing
            {
                killer.AtkShift -= spec.amount;
                killer.DefShift -= spec.amount;
                engine.Affected(card, killer, AffectKind.Weakened, spec.amount);
            }
            yield break;
        }
    }
}
