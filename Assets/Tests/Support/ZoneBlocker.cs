using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.Tests.Support
{
    // A test-only Continuous Spell effect: its player picks Count empty Monster Zones on the field (a ChooseZones question), and those zones cannot be used
    // while the card stays face-up. No shipped card asks a zone question; this keeps the question, its answer rules and the blocked-zone rules tested.
    public class ZoneBlocker : IEffect
    {
        public const int Count = 2;

        public static Card Make(string name = "Zone Blocker") => new Card(name, new ZoneBlocker()) { Continuous = true };

        public string CheckActivate(DuelEngine engine, Card card) =>
            engine.SelectableMonsterZones().Count >= Count ? null : $"There are not {Count} free Monster Zones to select.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var zones = engine.SelectableMonsterZones();
            int count = System.Math.Min(Count, zones.Count);
            if (count == 0) yield break;
            var prompt = Prompt.ChooseZones(card.Seat, $"Choose {count} Monster Zones that cannot be used.", zones, count, count);
            yield return prompt;
            card.BlockedZones = prompt.ChosenZones.Select(zone => new KeyValuePair<Seat, int>(zone.Seat, zone.Index)).ToList();
            engine.RefreshBlockedZones();
        }
    }
}
