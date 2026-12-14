using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Ashen Badger": this turn, opposing monsters deal no damage to you. Battle damage only: the team of the
    // card's player takes none for the rest of the turn, from every battle (also a direct attack). 2v2: both teammates share the team's pool.
    public class NoBattleDamage : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            card.Seat.Team.NoBattleDamageTurn = engine.TurnNumber;
            yield break;
        }
    }
}
