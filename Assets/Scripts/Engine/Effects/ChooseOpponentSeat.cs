using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Crimson Keeper" and the hand effects of the opponents: the opponent whose hand the card hits is chosen when the card is activated and kept (Docs/rules.md:
    // lasting effects name ONE opponent, . In 1v1 there is nobody to choose. The choice is stored in Card.ChosenSeat. Setting mode: null = Crimson Keeper,
    // "reveal" = the opponent who shows their hand (Ivory Totem, Night Warden), "look" = the opponent whose hand is looked at (Inspection). A card with a mode picks only
    // while it has no valid pick (the Bell asks each time it comes face-up; the pick is cleared when the card leaves the field).
    public class ChooseOpponentSeat : IEffect
    {
        private readonly EffectSpec spec;
        public ChooseOpponentSeat(EffectSpec spec = null) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            string mode = spec?.mode;
            if (mode != null && card.ChosenSeat != null && card.ChosenSeat.Team != card.Seat.Team) yield break;   // already picked
            string question = mode == "reveal" ? $"{card}: choose the opponent whose hand is shown."
                            : mode == "look" ? $"{card}: choose the opponent whose hand you look at."
                            : $"{card}: choose the opponent whose hand it hits.";
            var chosen = new List<Seat>();
            var ask = EffectSides.ChooseSeats(engine, card, "opponent", opponent => true, question, chosen);
            while (ask.MoveNext()) yield return ask.Current;
            card.ChosenSeat = chosen.FirstOrDefault();
        }
    }
}
