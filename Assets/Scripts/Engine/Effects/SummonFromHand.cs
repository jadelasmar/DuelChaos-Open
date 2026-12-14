using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Amber Wisp": when you have a face-up "Slate Sprite" (requiresName), play up to 2 Dragon-Type cards (monsterType, count) from your hand as Special Summons.
    // Each one is summoned face-up in Attack or Defense Position, as its player chooses.
    public class SummonFromHand : IEffect
    {
        private readonly EffectSpec spec;
        public SummonFromHand(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (!string.IsNullOrEmpty(spec.requiresName) && !card.Seat.Team.Monsters.Any(m => m.IsFaceUp && m.Name == spec.requiresName))
                return $"You need a face-up {spec.requiresName} on your side of the field.";
            if (!card.Seat.HasFreeMonsterZone) return "Your Monster Zones are full.";
            return Candidates(engine, card).Count > 0 ? null : $"You have no {spec.monsterType}-Type monster in your hand.";
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var candidates = Candidates(engine, card);
            int free = card.Seat.MonsterZones.Count(z => z == null);
            int most = System.Math.Min(spec.count, System.Math.Min(candidates.Count, free));
            if (most == 0) yield break;
            var pick = Prompt.ChooseCards(card.Seat, $"Choose up to {most} monster(s) to Special Summon.", candidates, 1, most);
            yield return pick;
            foreach (var monster in pick.ChosenCards)
            {
                var position = Prompt.ChooseOption(card.Seat, $"{monster}: position?", "Attack Position", "Defense Position");
                yield return position;
                engine.SpecialSummon(monster, position.ChosenOption == 0 ? Position.FaceUpAttack : Position.FaceUpDefense);
            }
        }

        private List<Card> Candidates(DuelEngine engine, Card card) =>
            card.Seat.Hand.Where(c => c.Kind == CardKind.Monster && c.MonsterType == spec.monsterType).ToList();
    }
}
