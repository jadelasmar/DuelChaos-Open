using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Usable only while an opponent has at most N Life Points (Copper Beacon, 3000): only the condition of the activation. What the
    // card does afterwards is a triggered effect of its own. Setting: amount (the most life points the opposing team may have). 2v2: the team's pool.
    public class ActivateIfFoeLifeAtMost : IEffect
    {
        private readonly EffectSpec spec;
        public ActivateIfFoeLifeAtMost(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            engine.OpposingTeam(card.Seat.Team).LifePoints <= spec.amount ? null : $"{card} needs the opponent to have {spec.amount} life points or less.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            yield break;
        }
    }
}
