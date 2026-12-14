using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Night Lantern": with at least 5 monsters in your Graveyard, up to 3 Normal monsters of 1500 ATK or less
    // go from your Graveyard to your hand. Settings: amount (how many monsters the Graveyard needs: 5), count (up to: 3), maxAtk (1500).
    // 2v2 (2v2: "your Graveyard" = both members of the team): both teammates' Graveyards count and are searched; the cards go to YOUR hand.
    public class TakeFromGraveyard : IEffect
    {
        private readonly EffectSpec spec;
        public TakeFromGraveyard(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            int monsters = card.Seat.Team.Seats.Sum(seat => seat.Graveyard.Count(c => c.Kind == CardKind.Monster));
            if (monsters < spec.amount) return $"{card} needs {spec.amount} or more Monster Cards in your Graveyard.";
            return Candidates(card).Count > 0 ? null : "There is no monster in your Graveyard that you can take.";
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var candidates = Candidates(card);
            if (candidates.Count == 0) yield break;
            var prompt = Prompt.ChooseCards(card.Seat, $"Choose up to {spec.count} monsters (no Effect monsters, {spec.maxAtk} ATK or less) to add to your hand.",
                candidates, 1, Math.Min(spec.count, candidates.Count));
            yield return prompt;
            foreach (var chosen in prompt.ChosenCards)
                if (chosen.Zone == Zone.Graveyard) engine.MoveCard(chosen, Zone.Hand, MoveCause.Other, -1, card.Seat);   // into the hand of the player who used the card
        }

        private List<Card> Candidates(Card card) =>
            card.Seat.Team.Seats.SelectMany(seat => seat.Graveyard).Where(c => c.Kind == CardKind.Monster && !c.IsEffectMonster && c.Attack <= spec.maxAtk).ToList();
    }
}
