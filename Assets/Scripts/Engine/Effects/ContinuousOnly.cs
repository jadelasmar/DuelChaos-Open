using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // A Continuous Spell / Trap that has only triggered effects ("Cobalt Harrier"): activating it does nothing by itself, it just stays on the field.
    public class ContinuousOnly : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) => null;
        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card) { yield break; }
    }
}
