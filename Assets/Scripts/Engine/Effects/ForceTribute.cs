using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Lunar Harrier": the opponent chooses 1 of THEIR monsters and offers it as a Tribute. Settings: side ("opponent"), count.
    // 2v2 (Jad, 2026-10-25): the player of the card picks WHICH opponent must offer a monster (an opponent with no monster cannot be picked), and that
    // opponent offers one of the monsters on their own field. With no monster on either opposing field nothing happens.
    public class ForceTribute : IEffect
    {
        private readonly EffectSpec spec;
        public ForceTribute(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            engine.Opponents(card.Seat).Any(seat => seat.Monsters.Any()) ? null : "The opponents have no monster to offer.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (engine.TributesBlocked) yield break;   // Velvet Mantle
            int count = spec.count > 0 ? spec.count : 1;

            var chosen = new List<Seat>();
            var ask = EffectSides.ChooseSeats(engine, card, "opponent", opponent => opponent.Monsters.Any(), $"{card}: choose the opponent who must offer a monster as a Tribute.", chosen);
            while (ask.MoveNext()) yield return ask.Current;
            if (chosen.Count == 0) yield break;

            var seat = chosen[0];
            var monsters = seat.Monsters.ToList();
            if (monsters.Count == 0) yield break;
            int number = System.Math.Min(count, monsters.Count);
            var prompt = Prompt.ChooseCards(seat, $"Choose {number} of your monsters to offer as a Tribute.", monsters, number, number);
            yield return prompt;
            foreach (var picked in prompt.ChosenCards)
                engine.MoveCard(picked, Zone.Graveyard, MoveCause.Tribute);
        }
    }
}
