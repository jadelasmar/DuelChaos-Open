using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Mossy Mantle" (FLIP: a Spell from your Graveyard back to your hand) and "Thorn Mantle" (a Trap Card). Setting: kind ("spell" / "trap").
    // 2v2: the Graveyards of your team; the card goes to YOUR hand.
    public class ReturnFromGraveyard : IEffect
    {
        private readonly EffectSpec spec;
        public ReturnFromGraveyard(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => Candidates(card).Count > 0 ? null : "There is no such card in your Graveyard.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var candidates = Candidates(card);
            if (candidates.Count == 0) yield break;
            var pick = Prompt.ChooseCards(card.Seat, $"Choose the {spec.kind} Card to return to your hand.", candidates, 1, 1);
            yield return pick;
            var chosen = pick.ChosenCards[0];
            if (chosen.Zone == Zone.Graveyard) engine.MoveCard(chosen, Zone.Hand, MoveCause.Other, -1, card.Seat);
        }

        private List<Card> Candidates(Card card) =>
            card.Seat.Team.Seats.SelectMany(seat => seat.Graveyard).Where(c => EffectSides.MatchesKind(c, spec.kind) && c.Kind != CardKind.Monster).ToList();
    }
}
