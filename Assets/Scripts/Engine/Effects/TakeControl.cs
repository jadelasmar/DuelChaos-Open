using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Opal Warden": take control of 1 of the opponent's monsters (whatever its position). Setting: mode "turn" = until the end of this turn
    // (the monster goes back to its owner in the End Phase), anything else = for good. Needs a free Monster Zone.
    public class TakeControl : IEffect, ITargeting
    {
        private readonly EffectSpec spec;
        public TakeControl(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (!card.Seat.HasFreeMonsterZone) return "Your Monster Zones are full.";
            return Targets(engine, card).Count > 0 ? null : "Your opponent has no monster.";
        }

        public List<Card> TargetCandidates(DuelEngine engine, Card card) => Targets(engine, card);

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var targets = Targets(engine, card);
            if (targets.Count == 0) yield break;
            // The player always chooses, even when only one card fits (Docs/rules.md).
            var prompt = Prompt.ChooseCards(card.Seat, "Choose the monster to take control of.", targets, 1, 1);
            yield return prompt;
            var target = prompt.ChosenCards[0];
            if (target.Zone != Zone.MonsterZone) yield break;   // gone meanwhile
            if (engine.ChangeControl(target, card.Seat))
            {
                target.ReturnControlAtEnd = spec.mode == "turn";
                // "until your next End Phase" (Cobalt Herald): this turn's End Phase in your own turn, otherwise the End Phase of your next turn
                if (spec.mode == "untilYourEnd") target.ReturnControlOnTurn = engine.ActiveSeat == card.Seat ? engine.TurnNumber : engine.NextTurnOfSeat(card.Seat);
            }
        }

        // (monsterType: only monsters of this Type, Cobalt Herald: Machine)
        private List<Card> Targets(DuelEngine engine, Card card) =>
            engine.Targetable(EffectSides.Monsters(engine, card, "opponent").Where(m => string.IsNullOrEmpty(spec.monsterType) || m.MonsterType == spec.monsterType).ToList());
    }
}
