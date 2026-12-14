using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Night Harrier": for one turn, every face-up monster swaps its original ATK and DEF; card-effect changes apply to
    // the new numbers. Monsters that arrive (or turn face-up) after the activation are left out: only the monsters that are face-up on the field when it resolves
    // are marked (Card.StatsSwappedOnTurn). The mark means "swapped during that turn", so it ends by itself with the turn. Both sides, 2v2 all four players.
    public class SwapAtkDef : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) =>
            FaceUpMonsters(engine).Count > 0 ? null : "There is no face-up monster.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            foreach (var monster in FaceUpMonsters(engine))
                monster.StatsSwappedOnTurn = engine.TurnNumber;
            yield break;
        }

        private static List<Card> FaceUpMonsters(DuelEngine engine) =>
            engine.TurnOrder.SelectMany(seat => seat.Monsters).Where(m => m.IsFaceUp).ToList();
    }
}
