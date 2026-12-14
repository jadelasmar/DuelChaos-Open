using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Once per turn" on an activated effect (Jade Wisp): counted per player and card name, so a second copy cannot use it again in the same turn
    // either. The use is spent when the effect is activated (also when it is negated), before the inner cost.
    public class OncePerTurnEffect : IEffect, ITargeting
    {
        private readonly IEffect inner;
        public OncePerTurnEffect(IEffect inner) { this.inner = inner; }

        public static bool UsedThisTurn(DuelEngine engine, Card card) =>
            card.Seat != null && card.Seat.EffectUsedOnTurn.TryGetValue(card.Name, out int turn) && turn == engine.TurnNumber;

        public string CheckActivate(DuelEngine engine, Card card) =>
            UsedThisTurn(engine, card) ? $"{card} can use its effect only once per turn." : inner.CheckActivate(engine, card);

        public IEnumerator<Prompt> PayCost(DuelEngine engine, Card card)
        {
            var seat = card.Seat;
            var cost = inner.PayCost(engine, card);
            while (cost.MoveNext()) yield return cost.Current;
            if (engine.TributeRefused) yield break;
            seat.EffectUsedOnTurn[card.Name] = engine.TurnNumber;   // (after the questions: a cancelled cost spends nothing; the seat is read first, a Tribute of itself moves it)
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card) => inner.Resolve(engine, card);
        public bool AcceptsTribute(DuelEngine engine, Card card, Card tribute) => inner.AcceptsTribute(engine, card, tribute);
        public List<Card> TargetCandidates(DuelEngine engine, Card card) => (inner as ITargeting)?.TargetCandidates(engine, card);
    }
}
