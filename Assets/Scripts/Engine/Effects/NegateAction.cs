using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Azure Harrier" (Counter Trap; its cost, half of your life points, is the setting costHalfLife): answers an opponent's Spell, Trap or summon of a
    // monster (a Special Summon too), negate the action and destroy the Spell, the Trap or the summoned monster.
    //   - It answers a link of a chain (the card has "alsoInChain"): that link is negated and the card destroyed;
    //   - or it answers in the window after a summon: the summoned monster is destroyed.
    // 2v2: an action of either opponent, never your teammate's.
    // Thorn Golem (mode "summonOnly", cost: Tribute 1 monster): negates a summon only, never a Spell or Trap.
    public class NegateAction : IEffect
    {
        private readonly EffectSpec spec;
        public NegateAction() { }
        public NegateAction(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (spec != null && spec.mode == "summonOnly" && engine.Chain.Count > 0) return "Only a summon can be negated.";
            if (engine.Chain.Count > 0)
            {
                var top = engine.Chain[engine.Chain.Count - 1].Card;
                return top.Kind != CardKind.Monster && top.Seat.Team != card.Seat.Team ? null : "There is no Spell or Trap activation of an opponent to negate.";
            }
            var window = engine.Window;
            if (window != null && window.Kind == WindowKind.Summoned && window.Subject != null && window.Subject.Zone == Zone.MonsterZone && window.Seat.Team != card.Seat.Team)
                return null;
            return "There is no summon or activation of an opponent to negate.";
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var myLink = engine.Chain.First(link => link.Card == card);
            if (myLink.Number > 1)
            {
                var below = engine.Chain[myLink.Number - 2];
                below.Negated = true;
                engine.Affected(card, below.Card, AffectKind.Negated);
                if (below.Card.Zone == Zone.SpellTrapZone || below.Card.Zone == Zone.FieldZone)
                    engine.MoveCard(below.Card, Zone.Graveyard, MoveCause.Destroyed);   // "and destroy it"
            }
            else
            {
                var summoned = engine.Window?.Subject;
                if (summoned != null && summoned.Zone == Zone.MonsterZone)
                {
                    engine.Affected(card, summoned, AffectKind.Negated);
                    engine.MoveCard(summoned, Zone.Graveyard, MoveCause.Destroyed);
                }
            }
            yield break;
        }
    }
}
