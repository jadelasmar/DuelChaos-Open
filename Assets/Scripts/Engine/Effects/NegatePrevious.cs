using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Placeholder "Test Counter F" (counter trap, speed 3): negate the chain link just below this one.
    public class NegatePrevious : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) =>
            engine.Chain.Count > 0 ? null : "There is nothing to negate.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var myLink = engine.Chain.First(link => link.Card == card);
            if (myLink.Number > 1)
                engine.Chain[myLink.Number - 2].Negated = true;   // Number is 1-based, the list is 0-based
            yield break;
        }
    }
}
