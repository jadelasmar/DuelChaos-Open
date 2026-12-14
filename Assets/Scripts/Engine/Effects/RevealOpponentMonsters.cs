using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Thorn Totem": when it is activated, the opponent's face-down monsters are turned face-up but stay in Defense Position, and their effects are
    // activated at once (FLIP effects start; Slate Keeper negates them). The card then stays on the field for the number of the opponent's turns in "turns"
    // (counting from the opponent's next turn); in that time the opponent's monsters can not attack (trait BlocksAttacks, checked in DuelEngine.CheckCanAttack).
    public class RevealOpponentMonsters : IEffect
    {
        private readonly EffectSpec spec;
        public RevealOpponentMonsters(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            card.TurnsLeft = spec.turns;
            foreach (var monster in EffectSides.Monsters(engine, card, "opponent").Where(m => !m.IsFaceUp).ToList())
                engine.SetPosition(monster, Position.FaceUpDefense);   // a FLIP effect starts
            yield break;
        }
    }
}
