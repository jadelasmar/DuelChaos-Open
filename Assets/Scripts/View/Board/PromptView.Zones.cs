using System.Collections.Generic;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // The zone-choice question (Gilded Golem): the slim bar at the bottom says what to do and counts the picks, the empty Monster Zones that may be chosen glow on the board
    // (BoardView.ZonePick) and a tap on one picks or drops it. Confirm answers with the indices of the picked zones (the same AnswerCards call as a card pick).
    public partial class PromptView
    {
        public IReadOnlyList<ZoneRef> PromptZones => prompt != null && prompt.Type == PromptType.ChooseZones ? prompt.Zones : null;
        public bool IsZonePick => IsOpen && PromptZones != null;
        public bool IsZonePicked(int index) => picked.Contains(index);

        // A tap on a Monster Zone of the board while the question is open: pick it, or drop it again.
        public void ZoneClicked(Seat seat, int index)
        {
            var zones = PromptZones;
            if (zones == null) return;
            for (int i = 0; i < zones.Count; i++)
                if (zones[i].Seat == seat && zones[i].Index == index) { Toggle(i); return; }
        }

        private void BuildZoneBar()
        {
            BuildBar();
            // Unlike the Compact-only padding in LayoutBar, the two zone-bar buttons grow on desktop too.
            float pad = -LayoutTuning.Current.touch.barTapPad;
            foreach (var button in new[] { barCancel, barConfirm })
                button.targetGraphic.raycastPadding = new Vector4(0, pad, 0, pad);
        }
    }
}
