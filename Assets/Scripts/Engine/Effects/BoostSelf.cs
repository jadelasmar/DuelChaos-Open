using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Thorn Harrier" (FLIP): this card gains 500 ATK and DEF while it stays on the field. Settings: atk, def.
    public class BoostSelf : IEffect
    {
        private readonly EffectSpec spec;
        public BoostSelf(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (card.Zone != Zone.MonsterZone) yield break;
            card.AtkShift += spec.atk;
            card.DefShift += spec.def;
            engine.Affected(card, card, AffectKind.Boosted, spec.atk);
        }
    }
}
