using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // A monster that dies when it is Normal Summoned (Crimson Beacon, Ashen Warden): a trigger of NormalSummoned. Setting mode "normalOnly": a Flip Summon
    // does not destroy it (Ashen Warden may only come up by a Flip Summon).
    public class DestroySelf : IEffect
    {
        private readonly EffectSpec spec;
        public DestroySelf(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (card.Zone != Zone.MonsterZone) yield break;
            if (spec.mode == "normalOnly" && card.SummonWasFlip) yield break;   // a Flip Summon
            engine.MoveCard(card, Zone.Graveyard, MoveCause.Destroyed);
            yield break;
        }
    }
}
