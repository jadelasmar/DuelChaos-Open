using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Placeholder "Test Spell C": choose one - your team gains 1000 LP, or the opposing team takes 500 damage.
    public class HealOrBurn : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var prompt = Prompt.ChooseOption(card.Seat, "Choose one:",
                "Your team gains 1000 LP",
                "Deal 500 damage to the opposing team");
            yield return prompt;

            if (prompt.ChosenOption == 0)
                engine.ChangeLifePoints(card.Seat.Team, 1000);
            else
                engine.ChangeLifePoints(engine.OpposingTeam(card.Seat.Team), -500);
        }
    }
}
