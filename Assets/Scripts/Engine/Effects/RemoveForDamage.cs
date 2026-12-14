using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Thorn Sprite" (FLIP): banish the top 3 cards of your Deck to deal 800 damage. "Hollow Crane" (FLIP): banish
    // 2 random cards of your hand to deal 800 damage. Settings: mode ("deck" / "hand"), count, amount (the damage).
    // Nothing happens if there are not enough cards.
    public class RemoveForDamage : IEffect
    {
        private readonly EffectSpec spec;
        public RemoveForDamage(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var seat = card.Seat;
            var pile = spec.mode == "hand" ? seat.Hand : seat.Deck;
            if (pile.Count < spec.count) yield break;
            for (int i = 0; i < spec.count; i++)
            {
                var removed = spec.mode == "hand" ? pile[engine.RandomNext(pile.Count)] : pile[pile.Count - 1];   // the top of a Deck is its last card
                engine.MoveCard(removed, Zone.Banished);
            }
            engine.InflictDamage(engine.OpposingTeam(seat.Team), spec.amount);
        }
    }
}
