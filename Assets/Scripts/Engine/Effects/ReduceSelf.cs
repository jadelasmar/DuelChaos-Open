using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Lunar Badger" (trigger KilledInBattle): it loses 200 ATK for every monster it destroys in battle. Setting: amount.
    public class ReduceSelf : IEffect
    {
        private readonly EffectSpec spec;
        public ReduceSelf(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (card.Zone != Zone.MonsterZone) yield break;
            card.AtkShift -= spec.amount;
            engine.Affected(card, card, AffectKind.Weakened, spec.amount);
        }
    }
}
