using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Placeholder "Test Quick Spell G" (quick spell, speed 2): draw 1 card.
    public class DrawOne : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            engine.Draw(card.Seat);
            yield break;
        }
    }
}
