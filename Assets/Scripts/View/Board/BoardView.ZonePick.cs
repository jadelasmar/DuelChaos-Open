using System;
using System.Collections.Generic;
using DuelChaos.Engine;
using TMPro;
using UnityEngine;

namespace DuelChaos.View
{
    // The board side of the zone-choice question (Gilded Golem) and of the zones it blocks. The zones that may be chosen glow like the zones a summon may use; a picked zone wears the
    // critical colour (UiTheme.critical); a blocked zone wears the danger colour and says so (UiTheme.affectStop). Nothing here allocates per frame.
    public partial class BoardView
    {
        private const float NarrowZone = 80;   // under this width (a phone) a blocked zone shows a cross, not a word
        private IReadOnlyList<ZoneRef> zoneOptions;   // null = no zone question is open
        private Func<int, bool> zonePicked;

        public void SetZonePick(IReadOnlyList<ZoneRef> options, Func<int, bool> picked)
        {
            zoneOptions = options;
            zonePicked = picked;
        }

        // 0 = not part of the question, 1 = may be chosen, 2 = chosen.
        private int ZonePickState(Slot slot)
        {
            if (zoneOptions == null || slot.Kind != ZoneKind.Monster) return 0;
            var seat = SeatOfZone(slot.Block, slot.Kind);
            for (int i = 0; i < zoneOptions.Count; i++)
                if (zoneOptions[i].Seat == seat && zoneOptions[i].Index == slot.Index) return zonePicked != null && zonePicked(i) ? 2 : 1;
            return 0;
        }

        private static bool IsBlocked(Slot slot)
        {
            var seat = slot.Kind == ZoneKind.Monster ? SeatOfZone(slot.Block, slot.Kind) : null;
            return seat != null && seat.IsMonsterZoneBlocked(slot.Index);
        }

        // Called for every slot after the usual colours: a chosen zone and a blocked zone get their own look.
        private void ApplyZoneMarks(Slot slot)
        {
            int state = ZonePickState(slot);
            bool blocked = state == 0 && IsBlocked(slot);
            if (slot.Mark == null && blocked) slot.Mark = MakeZoneMark(slot);
            if (slot.Mark != null) slot.Mark.gameObject.SetActive(blocked);
            if (state == 2)
            {
                var c = Theme.critical;
                slot.Frame.color = new Color(c.r, c.g, c.b, 1f);
                slot.Glow.color = new Color(c.r, c.g, c.b, 0.9f);
            }
            else if (blocked)
            {
                var c = Theme.affectStop;
                slot.Frame.color = new Color(c.r, c.g, c.b, 0.9f);
            }
        }

        private TextMeshProUGUI MakeZoneMark(Slot slot)
        {
            // A phone's zone is only about 50 units wide: the word would run out of it, so it is a cross there (24 units, above the 18-unit minimum).
            bool narrow = slot.Width < NarrowZone;
            var text = Ui.Text(slot.Rect, "Blocked", narrow ? "X" : "BLOCKED", narrow ? 24 : 15 * Mathf.Max(slot.Width / SlotW, 0.7f), Theme.affectStop, Theme.bodyBold, TextAlignmentOptions.Center);
            text.rectTransform.Fill();
            text.characterSpacing = narrow ? 0 : 4;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }
    }
}
