using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Three cards that change what a Monster Zone or a Tribute may be: Gilded Golem (zones that cannot be used), Slate Harrier (an opposing monster as a Tribute, no Battle Phase)
    // and Opal Lantern (a forced activation). Docs/rules.md and 30 (Jad, 2026-11-03).
    public partial class DuelEngine
    {
        // ---------- Gilded Golem ----------

        // Marks the zones that every face-up, not negated Gilded Golem has selected. Called after any card moved or turned over, and at each phase.
        private bool blockedZonesInPlay;   // some zone is blocked right now: every move may change what negates the card, so it is looked at again

        internal void RefreshBlockedZones()
        {
            foreach (var seat in TurnOrder) System.Array.Clear(seat.BlockedMonsterZones, 0, seat.BlockedMonsterZones.Length);
            foreach (var seat in TurnOrder)
                foreach (var card in seat.SpellTrapZones)
                    if (card != null && card.BlockedZones != null && card.IsFaceUp && !EffectNegated(card))
                        foreach (var zone in card.BlockedZones) zone.Key.BlockedMonsterZones[zone.Value] = true;
            blockedZonesInPlay = TurnOrder.Any(seat => seat.BlockedMonsterZones.Any(blocked => blocked));
        }

        // Every empty Monster Zone that Gilded Golem could select: any player's (the text says "on the field"), not occupied, not selected already.
        internal List<ZoneRef> SelectableMonsterZones()
        {
            var zones = new List<ZoneRef>();
            foreach (var seat in TurnOrder)
                for (int i = 0; i < Seat.MonsterZoneCount; i++)
                    if (seat.MonsterZones[i] == null && !seat.BlockedMonsterZones[i]) zones.Add(new ZoneRef(seat, i));
            return zones;
        }

        // ---------- Slate Harrier ----------

        // ---------- Opal Lantern ----------

    }
}
