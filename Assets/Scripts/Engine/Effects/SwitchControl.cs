using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Dusk Sprite" (FLIP): this card and one opposing monster trade sides.
    // No effect in the Battle Phase: a flip in the Battle Phase (attacked while face-down) does nothing.
    public class SwitchControl : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (engine.CurrentPhase == Phase.Battle || card.Zone != Zone.MonsterZone) yield break;
            var targets = engine.Targetable(EffectSides.Monsters(engine, card, "opponent"));
            if (targets.Count == 0) yield break;
            // The player always chooses, even when only one card fits (Docs/rules.md).
            var prompt = Prompt.ChooseCards(card.Seat, "Choose the monster to switch control of.", targets, 1, 1);
            yield return prompt;
            var target = prompt.ChosenCards[0];
            if (target.Zone == Zone.MonsterZone) engine.SwapControl(card, target);
        }
    }
}
