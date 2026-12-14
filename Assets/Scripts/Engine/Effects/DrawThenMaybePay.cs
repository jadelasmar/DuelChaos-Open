using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Placeholder "Test Spell B": draw 1 card. Then you may pay 1000 LP to draw 1 more.
    public class DrawThenMaybePay : IEffect
    {
        private const int Cost = 1000;

        public string CheckActivate(DuelEngine engine, Card card) => null;   // always allowed

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            engine.Draw(card.Seat);

            // Only offer the payment if the team can pay without dropping to 0.
            if (card.Seat.Team.LifePoints <= Cost)
                yield break;   // "yield break" ends the effect early

            var prompt = Prompt.YesNo(card.Seat, $"Pay {Cost} LP to draw 1 more card?");
            yield return prompt;

            if (prompt.Yes)
            {
                engine.ChangeLifePoints(card.Seat.Team, -Cost);
                engine.Draw(card.Seat);
            }
        }
    }
}
