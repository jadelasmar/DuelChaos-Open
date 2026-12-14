using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // From the field to the Graveyard, the owner may pay N Life Points to put it back on top of the Deck (Pale Mantle: 500).
    // A trigger of SentToGraveyard: the card is in the Graveyard when the question comes. Setting: amount.
    // Not asked when the controller could not pay (needs MORE life points than the cost, Docs/rules.md).
    public class PayToReturnToDeck : IEffect
    {
        private readonly EffectSpec spec;
        public PayToReturnToDeck(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var team = card.Owner.Team;
            if (card.Zone != Zone.Graveyard) yield break;
            if (spec.amount == 0)   // back on top of the Deck for free (Umber Golem, Silver Totem): nothing to pay, nothing to ask
            {
                engine.MoveCard(card, Zone.Deck);
                yield break;
            }
            if (team.LifePoints <= spec.amount) yield break;

            var ask = Prompt.YesNo(card.Owner, $"Pay {spec.amount} Life Points to put {card} on top of your Deck?");
            yield return ask;
            if (!ask.Yes) yield break;

            engine.ChangeLifePoints(team, -spec.amount);
            engine.MoveCard(card, Zone.Deck);   // the top of a Deck is the end of its list (see DuelEngine.Draw)
        }
    }
}
