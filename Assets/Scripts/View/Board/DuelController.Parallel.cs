using System.Collections;
using System.Collections.Generic;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // One card that boosts or weakens several monsters (Amber Golem, a Field Spell...) shows it on all of them at the same time (Jad, 2026-11-25): the beams leave
    // together and every monster's ATK / DEF rolls together, instead of one monster after the other. Only the messages that say the same thing in a row are joined:
    // the "boosted" messages of one source, then the stat changes the engine announces after them.
    public partial class DuelController
    {
        private readonly List<DuelMessage> parallel = new List<DuelMessage>();
        private int parallelRunning;

        private static bool IsBoostMessage(DuelMessage message, Card source) =>
            message is CardAffectedMessage affected && (affected.Kind == AffectKind.Boosted || affected.Kind == AffectKind.Weakened) && (source == null || affected.Source == source);

        // The message just taken from the inbox plus every following message of the same kind; false (and nothing taken) when there is no second one.
        private bool TakeParallel(DuelMessage first)
        {
            parallel.Clear();
            Card source = (first as CardAffectedMessage)?.Source;
            bool boosts = IsBoostMessage(first, null), stats = first is StatsChangedMessage;
            if (!boosts && !stats) return false;
            bool Same(DuelMessage m) => boosts ? IsBoostMessage(m, source) : m is StatsChangedMessage;
            if (inbox.Count == 0 || !Same(inbox.Peek())) return false;
            parallel.Add(first);
            while (inbox.Count > 0 && Same(inbox.Peek()))
            {
                var next = inbox.Dequeue();
                Handle(next);
                parallel.Add(next);
            }
            return true;
        }

        private IEnumerator RunParallel()
        {
            try
            {
                if (parallel[0] is CardAffectedMessage first)
                {
                    if (first.Source != null) yield return spell.Collapse(first.Source);   // the charging card releases once, before the beams
                    parallelRunning = 0;
                    foreach (var message in parallel)
                    {
                        var affected = (CardAffectedMessage)message;
                        parallelRunning++;
                        StartCoroutine(OneOfParallel(EffectAffected(affected.Source, affected.Target, affected.Kind, affected.Amount, collapse: false)));
                    }
                    while (parallelRunning > 0) yield return null;
                }
                else
                {
                    bool any = false;
                    foreach (var message in parallel) any |= StartStatsChange((StatsChangedMessage)message);
                    if (any) yield return fx.Wait(StatRollSeconds);
                }
            }
            finally
            {
                parallel.Clear();
                animating = false;   // the board is redrawn now, with everything that happened
                dirty = true;
                drawsInFlight.Clear();
            }
        }

        private IEnumerator OneOfParallel(IEnumerator effect)
        {
            try { yield return effect; }
            finally { parallelRunning--; }
        }
    }
}
