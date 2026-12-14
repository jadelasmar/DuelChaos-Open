using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Stone Keeper": increase the ATK of 1 selected face-up monster by 500 until the end of the turn. Setting: amount; mode "def": its DEF instead (Jade Warden).
    public class BoostAtk : IEffect, ITargeting
    {
        private readonly EffectSpec spec;
        public BoostAtk(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            Targets(engine).Count > 0 ? null : "There is no face-up monster.";

        public List<Card> TargetCandidates(DuelEngine engine, Card card) => Targets(engine);

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var targets = Targets(engine);
            if (targets.Count == 0) yield break;
            // The player always chooses, even when only one card fits (Docs/rules.md).
            bool def = spec.mode == "def";
            var prompt = Prompt.ChooseCards(card.Seat, $"Choose the monster that gets +{spec.amount} {(def ? "DEF" : "ATK")}.", targets, 1, 1);
            yield return prompt;
            var target = prompt.ChosenCards[0];
            if (target.Zone != Zone.MonsterZone) yield break;
            if (engine.IsUnaffectedBy(target, card)) { engine.Affected(card, target, AffectKind.Stopped); yield break; }
            if (def) target.TempDef += spec.amount;
            else target.TempAtk += spec.amount;
            engine.Affected(card, target, AffectKind.Boosted, spec.amount);
        }

        private static List<Card> Targets(DuelEngine engine) =>
            engine.Targetable(engine.TurnOrder.SelectMany(seat => seat.Monsters).Where(m => m.IsFaceUp).ToList());
    }
}
