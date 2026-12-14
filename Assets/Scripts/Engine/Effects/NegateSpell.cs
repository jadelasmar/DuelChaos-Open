using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Frost Mantle" (Counter Trap, discard 1 card as the cost): stops a Spell and destroys it. Needs a Spell as the link just below this one.
    // "Hollow Harrier" (cost: pay 1000 life points): the same for a Trap Card (setting kind "trap"). The cost is on the card's settings (CostedEffect).
    // "Silver Mantle" (a monster, Quick effect; setting side "opponent": only a Spell of the other team; onlyFoeTurn: only in the turn of a player of the other team;
    // the cost is offering itself, costTributeSelf).
    // "Cobalt Keeper" (mode "targeted"): only a Spell Card whose link records a target, i.e. one that designates exactly 1 monster (ITargeting, Docs/rules.md 12.34).
    // (Negating the activation and negating the effect are handled the same: the card goes to the Graveyard, nothing happens, Docs/rules.md 12.6.)
    public class NegateSpell : IEffect
    {
        private readonly EffectSpec spec;
        public NegateSpell(EffectSpec spec) { this.spec = spec; }

        private bool Traps => spec.kind == "trap";

        private bool Fits(ChainLink link) => (Traps ? EffectSides.IsTrap(link.Card) : EffectSides.IsSpell(link.Card)) && (spec.mode != "targeted" || link.Target != null);

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (spec.onlyFoeTurn && engine.ActiveSeat.Team == card.Seat.Team) return $"{card} can only be used during your opponent's turn.";
            if (engine.Chain.Count == 0 || !Fits(engine.Chain[engine.Chain.Count - 1]))
                return Traps ? "There is no Trap Card to negate." : spec.mode == "targeted" ? "There is no Spell Card that designates 1 monster." : "There is no Spell Card to negate.";
            if (spec.side == "opponent" && engine.Chain[engine.Chain.Count - 1].Card.Seat.Team == card.Seat.Team)
                return "Only a Spell Card that your opponent activates can be negated.";
            return null;
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var myLink = engine.Chain.First(link => link.Card == card);
            if (myLink.Number > 1)
            {
                var below = engine.Chain[myLink.Number - 2];
                below.Negated = true;
                engine.Affected(card, below.Card, AffectKind.Negated);
                if (below.Card.Zone == Zone.SpellTrapZone || below.Card.Zone == Zone.FieldZone)   // a Field Spell is a Spell Card too
                    engine.MoveCard(below.Card, Zone.Graveyard, MoveCause.Destroyed);   // "and destroy it"
            }
            yield break;
        }
    }
}
