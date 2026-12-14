using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Crimson Herald": while a face-up monster named requiresName ("Mossy Golem") is on the field (either side: the text says "on the field"),
    // Special Summon a monster named in "name" (names split by "|") from your hand or Deck, face-up in Attack or Defense
    // Position. The Deck is shuffled afterwards. requiresName is optional (Amber Herald needs none) and mode "deck" means "from your Deck" only.
    public class SummonNamed : IEffect
    {
        private readonly EffectSpec spec;
        public SummonNamed(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (!string.IsNullOrEmpty(spec.requiresName) && !engine.Teams.SelectMany(team => team.Monsters).Any(m => m.IsFaceUp && m.Name == spec.requiresName))
                return $"You need a face-up {spec.requiresName} on the field.";
            if (Candidates(engine, card.Seat).Count == 0) return "There is no monster to summon in your hand or Deck.";
            return card.Seat.HasFreeMonsterZone ? null : "Your monster zones are full.";
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var seat = card.Seat;
            var candidates = Candidates(engine, seat);
            if (candidates.Count > 0 && seat.HasFreeMonsterZone)
            {
                var pick = Prompt.ChooseCards(seat, "Choose the monster to Special Summon.", candidates, 1, 1);
                yield return pick;
                var position = Prompt.ChooseOption(seat, "Choose its position:", "Attack Position", "Defense Position");
                yield return position;
                engine.SpecialSummon(pick.ChosenCards[0], position.ChosenOption == 0 ? Position.FaceUpAttack : Position.FaceUpDefense, null, card);
            }
            engine.ShuffleDeck(seat);
        }

        // Monsters of the right names in the hand or the Deck.
        private List<Card> Candidates(DuelEngine engine, Seat seat)
        {
            var names = spec.name.Split('|');
            // mode "deck" (Amber Herald): only from the Deck; otherwise from the hand or the Deck (Crimson Herald)
            return (spec.mode == "deck" ? seat.Deck : seat.Hand.Concat(seat.Deck).ToList())
                .Where(c => c.Kind == CardKind.Monster && names.Contains(c.Name))
                .ToList();
        }
    }
}
