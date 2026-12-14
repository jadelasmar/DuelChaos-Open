using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Gain or lose life points. Settings: side (whose team), mode ("gain" or "damage"), amount, per ("monsterOnField": amount for each monster;
    // "halfTributeAtk": half of the ATK of the monster offered as the cost; "triggerAmount": the damage that started this triggered effect).
    // "both players" in 2v2 changes each TEAM once (the shared pool); the sources do not say more.
    public class ChangeLife : IEffect
    {
        private readonly EffectSpec spec;
        public ChangeLife(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (spec.mode2 == "ifFlipped" && !card.WasFlipped) yield break;   // Brass Wisp: "after this card is flipped"
            int amount = spec.amount;
            if (spec.per == "monsterOnField")
                amount *= engine.Teams.SelectMany(team => team.Monsters).Count();
            else if (spec.per == "triggerAmount")
                amount = card.TriggerAmount;   // Frost Harrier: as much as the direct damage that was inflicted
            else if (spec.per == "attackerAtk")
                amount = engine.Window?.Attacker?.Attack ?? 0;   // Slate Herald: as much as the ATK of the monster that attacks
            else if (spec.per == "copiesInGraveyard")   // Jade Lantern, Cobalt Beacon: +count for every other copy of this card in your Graveyards
                amount += spec.count * card.Seat.Team.Seats.SelectMany(seat => seat.Graveyard).Count(c => c.Name == card.Name);
            else if (spec.per == "opposingBanishedMonsters")   // Copper Golem
                amount *= engine.Opponents(card.Seat).SelectMany(seat => seat.Banished).Count(c => c.Kind == CardKind.Monster && !c.IsToken);
            else if (spec.per == "opposingSpellTrap")   // Iron Keeper: every Spell and Trap Card the opponent has on the field (Field Spell too)
                amount *= EffectSides.SpellTraps(engine, card, "opponent").Count;
            else if (spec.per == "halfTributeAtk")
                amount = card.CostAtk / 2;   // half of the ATK the offered monster had on the field
            if (spec.mode == "damage") amount = -amount;

            foreach (var team in EffectSides.Teams(engine, card, spec.side))
            {
                if (amount < 0 && spec.mode == "damage")
                {
                    engine.InflictDamage(team, -amount);
                    continue;
                }
                engine.ChangeLifePoints(team, amount);
            }
            yield break;
        }
    }
}
