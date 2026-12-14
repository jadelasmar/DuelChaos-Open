using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Targets recorded on the chain link (ITargeting) and what answers them.
    public partial class DuelEngine
    {
        // The monster picked by the last PickTarget (null when the card designates nothing). A field, not a result: PickTarget is a pausable iterator.
        private Card pickedTarget;

        // Asked with the activation of a Spell or Trap that implements ITargeting, before its cost is paid.
        private IEnumerator<Prompt> PickTarget(Card card)
        {
            pickedTarget = null;
            var candidates = card.Kind == CardKind.Monster ? null : (card.Effect as ITargeting)?.TargetCandidates(this, card);
            if (candidates == null || candidates.Count == 0) yield break;
            // The player always chooses, even when only one card fits (Docs/rules.md).
            var prompt = Prompt.ChooseCards(card.Seat, $"Choose the monster that {card} designates.", candidates, 1, 1);
            yield return prompt;
            pickedTarget = prompt.ChosenCards[0];
        }

        // The effect of a link. A recorded target answers the first single-card pick of the effect (the same list it would show, so the rule checks stay in the block);
        // when the target is no longer in that list, or the effect never asked, it fizzles: nothing happens and the card goes to the Graveyard.
        private IEnumerator<Prompt> ResolveEffect(ChainLink link)
        {
            var effect = link.Card.Effect.Resolve(this, link.Card);
            bool waiting = link.Target != null;
            while (!IsOver && effect.MoveNext())
            {
                var prompt = effect.Current;
                if (waiting && prompt.Type == PromptType.ChooseCards && prompt.Seat == link.Card.Seat && prompt.Min == 1 && prompt.Max == 1)
                {
                    waiting = false;
                    int index = -1;
                    for (int i = 0; i < prompt.Cards.Count; i++)
                        if (prompt.Cards[i] == link.Target) { index = i; break; }
                    if (index < 0) { link.Fizzled = true; yield break; }
                    prompt.Answer = new[] { index };   // answered by the recorded target: nobody is asked twice
                    continue;
                }
                yield return prompt;
            }
            if (waiting) link.Fizzled = true;
        }

    }
}
