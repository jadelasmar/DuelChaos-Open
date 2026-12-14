using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Change battle positions by effect. Settings: side, count (0 = all, otherwise chosen), mode:
    //   "attack"  -> face-up Attack Position (a face-down monster is flipped face-up too),
    //   "defense" -> Defense Position (face-up monsters in Attack Position only),
    //   "toggle"  -> the other position (face-up monsters only).
    // Effects do not use up the monster's own once-per-turn position change.
    public class ChangeMonsterPosition : IEffect, ITargeting
    {
        private readonly EffectSpec spec;
        public ChangeMonsterPosition(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            Candidates(engine, card).Count == 0 ? "There is no monster whose position can change." : null;

        public List<Card> TargetCandidates(DuelEngine engine, Card card) => spec.count == 1 ? Candidates(engine, card) : null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var targets = Candidates(engine, card);
            // The player always chooses, even when only one card fits (Docs/rules.md).
            int pick = Math.Min(spec.count, targets.Count);
            if (spec.count > 0 && targets.Count > 0)
            {
                var prompt = Prompt.ChooseCards(card.Seat, $"Choose {pick} monster(s).", targets, pick, pick);
                yield return prompt;
                targets = prompt.ChosenCards;
            }

            foreach (var target in targets)
            {
                var position = spec.mode == "attack" ? Position.FaceUpAttack
                             : spec.mode == "defense" ? Position.FaceUpDefense
                             : target.Position == Position.FaceUpAttack ? Position.FaceUpDefense : Position.FaceUpAttack;
                engine.SetPosition(target, position);
            }
        }

        private List<Card> Candidates(DuelEngine engine, Card card)
        {
            var monsters = EffectSides.Monsters(engine, card, spec.side);
            if (spec.count > 0) monsters = engine.Targetable(monsters);   // one that picks designates (Slate Sprite); "all" does not
            switch (spec.mode)
            {
                case "attack": return monsters.Where(m => m.Position != Position.FaceUpAttack).ToList();
                case "defense": return monsters.Where(m => m.Position == Position.FaceUpAttack).ToList();
                default: return monsters.Where(m => m.IsFaceUp).ToList();
            }
        }
    }
}
