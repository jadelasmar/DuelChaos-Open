using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // A card whose activation does nothing by itself but may have a cost: "Opal Wisp" (it costs 1000 Life Points to activate). Its lasting rule is a trait.
    public class DoNothing : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            yield break;
        }
    }
}
