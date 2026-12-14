using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Mossy Herald" (its activation): every face-up monster of the "monsterType" Type turns to Defense Position. The rule that keeps them
    // there is the card's lasting rule "keepInDefense" (they cannot change position or attack while the card is face-up).
    public class SwitchTypeToDefense : IEffect
    {
        private readonly EffectSpec spec;
        public SwitchTypeToDefense(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            foreach (var monster in engine.TurnOrder.SelectMany(seat => seat.Monsters).Where(m => m.IsFaceUp && m.MonsterType == spec.monsterType && m.Position == Position.FaceUpAttack).ToList())
                engine.SetPosition(monster, Position.FaceUpDefense);
            yield break;
        }
    }
}
