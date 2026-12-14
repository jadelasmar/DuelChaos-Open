using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Destroy Spell / Trap cards, or (mode "return") send them back to their owner's hand.
    // Settings: side, kind ("spell" / "trap" / "any"), count (0 = all, otherwise chosen), faceUp (only face-up ones),
    // flipCheck (the chosen card is flipped face-up first; it is destroyed only if it is the right kind, otherwise it goes back face-down).
    public class DestroySpellTrap : IEffect
    {
        private readonly EffectSpec spec;
        public DestroySpellTrap(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            spec.count > 0 && Candidates(engine, card).Count < spec.count ? "There is no Spell / Trap Card to choose." : null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var targets = Candidates(engine, card);
            // The player always chooses, even when only one card fits (Docs/rules.md).
            int pick = Math.Min(spec.count, targets.Count);
            if (spec.count > 0 && targets.Count > 0)
            {
                var prompt = Prompt.ChooseCards(card.Seat, $"Choose {pick} Spell / Trap Card(s).", targets, pick, pick);
                yield return prompt;
                targets = prompt.ChosenCards;
            }

            foreach (var target in targets.ToList())
            {
                if (target.Zone != Zone.SpellTrapZone && target.Zone != Zone.FieldZone) continue;   // gone meanwhile
                if (spec.flipCheck && !target.IsFaceUp)
                {
                    engine.SetPosition(target, Position.FaceUpAttack);   // revealed; its effect is not activated
                    if (!EffectSides.MatchesKind(target, spec.kind))
                    {
                        engine.SetPosition(target, Position.FaceDownDefense);   // wrong kind: back face-down
                        continue;
                    }
                }
                if (spec.mode == "return") engine.MoveCard(target, Zone.Hand);
                else engine.MoveCard(target, Zone.Graveyard, MoveCause.Destroyed);
            }
        }

        // flipCheck: face-down cards of any kind may be chosen (they are revealed first), face-up ones only if they are the right kind.
        private List<Card> Candidates(DuelEngine engine, Card card) =>
            EffectSides.SpellTraps(engine, card, spec.side)
                .Where(other => (!spec.faceUp || other.IsFaceUp) && (!spec.faceDown || !other.IsFaceUp)
                                && (EffectSides.MatchesKind(other, spec.kind) || (spec.flipCheck && !other.IsFaceUp)))
                .ToList();
    }
}
