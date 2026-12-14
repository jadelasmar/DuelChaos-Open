using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Opt-in for a Spell or Trap effect that designates exactly 1 monster (Jad, 2026-11-05, Docs/rules.md and 34). The engine asks the player for
    // that monster when the card is activated and records it on the chain link (ChainLink.Target), so that other cards can answer it (Cobalt Keeper, Copper Crane,
    // Shift, Velvet Lantern). At resolution the effect runs as before and its first single-card pick is answered with the recorded target; a target that is no longer
    // offered ends the effect (12.5).
    // The effect returns the monsters it may designate, or null when this instance designates nothing (a "destroy all" setting, a count above 1, the lowest ATK).
    public interface ITargeting
    {
        List<Card> TargetCandidates(DuelEngine engine, Card card);
    }
}
