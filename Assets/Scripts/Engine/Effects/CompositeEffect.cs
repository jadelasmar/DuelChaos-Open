using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Several effects on one card, done one after the other ("Umber Wisp": damage the opponent, then damage yourself).
    // It can only be activated when every part can.
    public class CompositeEffect : IEffect, ITargeting
    {
        private readonly IList<IEffect> parts;
        public CompositeEffect(IList<IEffect> parts) { this.parts = parts; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            parts.Select(part => part.CheckActivate(engine, card)).FirstOrDefault(reason => reason != null);

        // The first part picks (it is the first question of the card); a card with another picking part later designates nothing here.
        public List<Card> TargetCandidates(DuelEngine engine, Card card) => (parts[0] as ITargeting)?.TargetCandidates(engine, card);

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            foreach (var part in parts)
            {
                var steps = part.Resolve(engine, card);
                while (!engine.IsOver && steps.MoveNext())
                    yield return steps.Current;
            }
        }
    }
}
