using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Thorn Beacon" (Counter Trap): when the opponent attacks, all attacks are negated and the opponent's Battle Phase ends.
    // Used in the AttackDeclared window.
    public class NegateAttack : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) =>
            engine.Window != null && engine.Window.Kind == WindowKind.AttackDeclared ? null : "There is no attack to negate.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (engine.Window != null && engine.Window.Kind == WindowKind.AttackDeclared)
            {
                engine.Window.AttackNegated = true;   // the Damage Step never happens
                engine.Affected(card, engine.Window.Attacker, AffectKind.Stopped);
                engine.EndBattlePhase();
            }
            yield break;
        }
    }
}
