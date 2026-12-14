using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Placeholder "Test Trap E" (trap, speed 2): the opposing team takes 300 damage.
    public class DamageOpponents : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            engine.ChangeLifePoints(engine.OpposingTeam(card.Seat.Team), -300);
            yield break;   // no questions to ask; "yield break" still makes this an iterator
        }
    }
}
