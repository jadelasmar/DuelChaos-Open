using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Gilded Wisp": each player of the chosen side takes 1 monster from THEIR OWN Graveyard and Special Summons it face-down in Defense
    // Position, all at the same time (everybody chooses first, then they appear). Settings: side. 2v2: "all" = all four players; a player
    // who cannot summon is skipped (rulebook 12 item 25).
    public class SummonFromGraveyard : IEffect
    {
        private readonly EffectSpec spec;
        public SummonFromGraveyard(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            EffectSides.PossibleSeats(engine, card, spec.side).Any(seat => CanSummon(engine, seat)) ? null : "No monster can be summoned from a Graveyard.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (spec.mode2 == "ifFlipped" && !card.WasFlipped) yield break;   // Copper Totem: "After this card is flipped"
            var seats = new List<Seat>();
            var ask = EffectSides.ChooseSeats(engine, card, spec.side, opponent => CanSummon(engine, opponent),
                $"{card}: choose the opponent who also summons a monster from their Graveyard.", seats);
            while (ask.MoveNext()) yield return ask.Current;
            var chosen = new List<Card>();
            foreach (var seat in seats.Where(seat => CanSummon(engine, seat)))
            {
                var prompt = Prompt.ChooseCards(seat, "Choose a monster from your Graveyard.", Monsters(engine, seat), 1, 1);
                yield return prompt;
                chosen.Add(prompt.ChosenCards[0]);
            }
            foreach (var monster in chosen)
            {
                if (!monster.Seat.HasFreeMonsterZone) continue;   // the zones may have filled up meanwhile
                var position = Position.FaceDownDefense;   // Gilded Wisp: face-down = Set (Jade Harrier may answer)
                if (spec.mode == "choose")   // Copper Totem: face-up Attack Position or face-down Defense Position
                {
                    var ask2 = Prompt.ChooseOption(monster.Owner, $"{monster}: face-up Attack Position or face-down Defense Position?", "Attack Position", "Defense Position (face-down)");
                    yield return ask2;
                    position = ask2.ChosenOption == 0 ? Position.FaceUpAttack : Position.FaceDownDefense;
                }
                engine.SpecialSummon(monster, position);
            }
        }

        private static List<Card> Monsters(DuelEngine engine, Seat seat) => seat.Graveyard.Where(c => c.Kind == CardKind.Monster).ToList();
        private static bool CanSummon(DuelEngine engine, Seat seat) => Monsters(engine, seat).Count > 0 && seat.HasFreeMonsterZone;
    }
}
