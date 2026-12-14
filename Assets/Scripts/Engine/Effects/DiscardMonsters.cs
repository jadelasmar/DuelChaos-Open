using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Azure Totem": discard up to N monster cards from your hand. Setting: count (the most that may be discarded).
    public class DiscardMonsters : IEffect
    {
        private readonly EffectSpec spec;
        public DiscardMonsters(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) =>
            card.Seat.Hand.Any(c => c.Kind == CardKind.Monster) ? null : "You have no monster card in your hand.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var monsters = card.Seat.Hand.Where(c => c.Kind == CardKind.Monster).ToList();
            var prompt = Prompt.ChooseCards(card.Seat, $"Discard up to {spec.count} monster card(s).", monsters, 0, Math.Min(spec.count, monsters.Count));
            yield return prompt;
            foreach (var chosen in prompt.ChosenCards)
                engine.DiscardByEffect(chosen);
        }
    }
}
