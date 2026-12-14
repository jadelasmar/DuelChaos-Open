using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // An upkeep: pay N Life Points in each of your Standby Phases or lose the card (Slate Mantle: 100). A trigger of YourStandby.
    // Setting: amount. Default (Docs/rules.md, paying life points): you need MORE life points than the cost, so a player who would drop
    // to 0 can not pay and the card is destroyed instead.
    public class PayOrDestroy : IEffect
    {
        private readonly EffectSpec spec;
        public PayOrDestroy(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var team = card.Seat.Team;
            // "Pay N Life Points or destroy this card": the player may let it go even with enough life points (Jad, 2026-11-19).
            bool pay = false;
            if (team.LifePoints > spec.amount && spec.mode == "forced") pay = true;   // Crimson Golem cannot be let go: always paid unless that kills you (Jad, 2026-11-19)
            else if (team.LifePoints > spec.amount)
            {
                var ask = Prompt.YesNo(card.Seat, $"Pay {spec.amount} Life Points to keep {card}? (No destroys it.)");
                yield return ask;
                pay = ask.Yes;
            }
            if (pay) engine.ChangeLifePoints(team, -spec.amount);
            else if (card.Zone == Zone.SpellTrapZone || card.Zone == Zone.MonsterZone)
                engine.MoveCard(card, Zone.Graveyard, MoveCause.Destroyed);
        }
    }
}
