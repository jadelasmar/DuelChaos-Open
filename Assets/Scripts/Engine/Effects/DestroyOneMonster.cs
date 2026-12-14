using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Placeholder "Test Spell A": choose 1 monster on the field and destroy it.
    public class DestroyOneMonster : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) =>
            AllMonsters(engine).Any() ? null : "There is no monster to destroy.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var prompt = Prompt.ChooseCards(card.Seat, "Choose a monster to destroy.", AllMonsters(engine), 1, 1);
            yield return prompt;   // pause until the seat picks

            engine.MoveCard(prompt.ChosenCards[0], Zone.Graveyard, MoveCause.Destroyed);
        }

        private static List<Card> AllMonsters(DuelEngine engine) =>
            engine.Teams.SelectMany(team => team.Monsters).ToList();
    }
}
