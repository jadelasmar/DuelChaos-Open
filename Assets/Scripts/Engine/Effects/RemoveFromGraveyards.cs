using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Cards from the Graveyards are removed from play: "Brass Totem" (up to 5 cards from any Graveyard, yours or the opponents'; side "all") and
    // "Brass Golem" (2 Monster Cards from the opponents' Graveyards; side "opponent", monsters only) and "Silver Sprite" (trigger: up to 2 cards of any kind,
    // optional: setting optional). Settings: side, count (how many), mode "monsters". Nothing can be removed while a face-up Kycoo of the other team stands on the field.
    public class RemoveFromGraveyards : IEffect
    {
        private readonly EffectSpec spec;
        public RemoveFromGraveyards(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => Candidates(engine, card).Count > 0 ? null : "There is no card to remove from play.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var candidates = Candidates(engine, card);
            if (candidates.Count == 0) yield break;
            // Brass Totem: "up to 5" (any number from 1); Brass Golem: "Select 2" (or all there are); Kycoo ("you can ... up to 2"): none is allowed too.
            int max = System.Math.Min(spec.count, candidates.Count);
            bool upTo = spec.side == "all" || spec.optional;
            int min = spec.optional ? 0 : spec.side == "all" ? 1 : max;
            var prompt = Prompt.ChooseCards(card.Seat, $"Choose {(upTo ? "up to " : "")}{max} card(s) to remove from play.", candidates, min, max);
            yield return prompt;
            foreach (var chosen in prompt.ChosenCards)
                if (chosen.Zone == Zone.Graveyard) engine.MoveCard(chosen, Zone.Banished);
        }

        private List<Card> Candidates(DuelEngine engine, Card card)
        {
            if (engine.GraveyardBanishBlocked(card.Seat.Team)) return new List<Card>();
            var seats = spec.side == "all" ? engine.TurnOrder.ToList() : engine.Opponents(card.Seat);
            return seats.SelectMany(seat => seat.Graveyard).Where(c => spec.mode != "monsters" || c.Kind == CardKind.Monster).ToList();
        }
    }
}
