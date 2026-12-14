using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Copies of the same name come from the Deck to the field: Thorn Crane (500 damage and the copies face-up in Attack Position, when it is sent to the
    // Graveyard by battle), Velvet Beacon (1000 LP and the copies face-down in Defense Position), Brass Warden (FLIP: 1 copy face-down in Defense Position).
    // Settings: count (how many at most, 0 = all of them), mode ("faceDown" or face-up Attack). The Deck is then shuffled. The copies come as long as there are free Monster Zones.
    public class SummonSameName : IEffect
    {
        private readonly EffectSpec spec;
        public SummonSameName(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var seat = card.Owner;
            var copies = seat.Deck.Where(c => c.Kind == CardKind.Monster && c.Name == card.Name).ToList();
            int free = seat.MonsterZones.Count(z => z == null);
            int limit = System.Math.Min(System.Math.Min(spec.count > 0 ? spec.count : copies.Count, copies.Count), free);
            if (limit > 0 && engine.SummonLockReason(seat) == null && engine.SpecialSummonsStopped() == null)
            {
                // "You can Special Summon any number of ..." (Thorn Crane, Velvet Beacon; Brass Warden: 1): the player picks how many, none included.
                var pick = Prompt.ChooseCards(seat, $"{card}: Special Summon up to {limit} {card.Name} from your Deck (or none).", copies, 0, limit);
                yield return pick;
                foreach (var copy in pick.ChosenCards)
                {
                    if (!seat.HasFreeMonsterZone || copy.Zone != Zone.Deck) break;
                    engine.SpecialSummon(copy, spec.mode == "faceDown" ? Position.FaceDownDefense : Position.FaceUpAttack);
                }
            }
            engine.ShuffleDeck(seat);
        }
    }
}
