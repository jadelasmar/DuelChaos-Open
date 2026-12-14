using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // A Spell that stays on the field for a number of its owner's Standby Phases and is then destroyed ("For 2 of your opponent's turns... Following the second turn,
    // this card is destroyed": Umber Beacon). The lasting rule itself is a trait of the card (BlocksAllAttacks); this block only starts the count.
    // Setting: turns. The count goes down in each Standby Phase of the player who played the card (DuelEngine.CountDownStayingCards).
    public class StayForTurns : IEffect
    {
        private readonly EffectSpec spec;
        public StayForTurns(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            card.TurnsLeft = spec.turns;
            yield break;
        }
    }
}
