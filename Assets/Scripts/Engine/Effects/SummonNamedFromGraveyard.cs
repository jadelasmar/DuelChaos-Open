using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Pale Warden" (trigger: destroyed): "You can target 1 "Umber Lantern" or 1 "Rust Crane" in your GY; Special Summon
    // that target." Settings: name (the names, separated by "|"), optional. The monster is Special Summoned face-up in the position its player chooses.
    public class SummonNamedFromGraveyard : IEffect
    {
        private readonly EffectSpec spec;
        public SummonNamedFromGraveyard(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var seat = card.Owner;
            var names = spec.name.Split('|');
            var candidates = seat.Graveyard.Where(c => c != card && c.Kind == CardKind.Monster && names.Contains(c.Name)).ToList();
            if (candidates.Count == 0 || !seat.HasFreeMonsterZone || engine.SummonLockReason(seat) != null || engine.SpecialSummonsStopped() != null) yield break;
            var pick = Prompt.ChooseCards(seat, $"{card}: Special Summon {string.Join(" or ", names)} from your Graveyard{(spec.optional ? " (or none)" : "")}.", candidates, spec.optional ? 0 : 1, 1);
            yield return pick;
            if (pick.Answer.Length == 0) yield break;
            var monster = pick.ChosenCards[0];
            var position = Prompt.ChoosePosition(seat, "Choose its position.", monster);
            yield return position;
            if (monster.Zone != Zone.Graveyard || !seat.HasFreeMonsterZone) yield break;
            engine.SpecialSummon(monster, position.ChosenPosition, seat, card);
        }
    }
}
