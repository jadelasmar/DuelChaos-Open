using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Return monsters from the field to their owners' hands ("Lunar Golem": FLIP: any one monster on the field, face-up or face-down; "Ember Keeper":
    // FLIP: you can return up to 2 monsters). Settings: side ("all": every monster on the field, 2v2: all four players' monsters), count (how many at most),
    // optional ("you can ... up to": the player may choose fewer, even none). A returned monster's Equip Cards fall off (DuelEngine.AfterMove).
    public class ReturnToHand : IEffect, ITargeting
    {
        private readonly EffectSpec spec;
        public ReturnToHand(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            Candidates(engine, card).Count > 0 ? null : "There is no monster on the field.";

        public List<Card> TargetCandidates(DuelEngine engine, Card card) => spec.count <= 1 && !spec.optional ? Candidates(engine, card) : null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var targets = Candidates(engine, card);
            if (targets.Count == 0) yield break;
            int most = Math.Min(Math.Max(spec.count, 1), targets.Count);
            // The player always chooses, even when only one card fits (Docs/rules.md).
            var prompt = Prompt.ChooseCards(card.Seat, most == 1 ? "Choose the monster to return to its owner's hand." : $"Choose up to {most} monsters to return to their owners' hands.",
                targets, spec.optional ? 0 : most, most);
            yield return prompt;
            foreach (var target in prompt.ChosenCards)
                if (target.Zone == Zone.MonsterZone) engine.MoveCard(target, Zone.Hand);   // it goes to its OWNER's hand
        }

        // Any position: a face-down monster may be chosen too ("regardless of position").
        private List<Card> Candidates(DuelEngine engine, Card card) => engine.Targetable(EffectSides.Monsters(engine, card, string.IsNullOrEmpty(spec.side) ? "all" : spec.side).ToList());
    }
}
