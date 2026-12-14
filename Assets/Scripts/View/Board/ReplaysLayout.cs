using UnityEngine;

namespace DuelChaos.View
{
    // Where everything on the Replays screen lies: rects only, no Unity objects, so a test can try any screen shape. A top bar (Back and the
    // title), the list of saved duels under it (a row each: what, who, how it ended, Watch and Delete) and a line for messages at the foot. Designed on 1280 x 720
    // (K = canvas units per design unit); one layout for touch and mouse. Rects of the screen are in the safe area's units with the origin at the TOP-LEFT (y down);
    // the rects of a row are relative to the row.
    public sealed class ReplaysLayout
    {
        public const float DesignW = 1280, DesignH = 720;
        public const float MinTap = 48;   // never scaled down by K

        public float K;
        public float MinText = 18;
        public Rect TopBar, BackButton, Title, List, Status;
        public float RowHeight;
        public Rect RowTitle, RowSub, RowNote, RowWatch, RowDelete;

        public static ReplaysLayout Make(float width, float height)
        {
            var t = LayoutTuning.Current.replay;
            var l = new ReplaysLayout { K = Mathf.Min(width / DesignW, height / DesignH) };
            float k = l.K, m = t.margin * k, gap = t.gap * k, inner = t.inner * k, barY = t.barY * k, barH = Mathf.Max(MinTap, t.barHeight * k), statusH = 36 * k;

            l.TopBar = new Rect(m, barY, width - 2 * m, barH);
            l.BackButton = new Rect(m, barY, t.backWidth * k, barH);
            l.Title = new Rect(l.BackButton.xMax + gap, barY, 360 * k, barH);
            float listY = barY + barH + gap;
            l.Status = new Rect(m, height - m - statusH, width - 2 * m, statusH);
            l.List = new Rect(m, listY, width - 2 * m, Mathf.Max(0, l.Status.y - gap - listY));

            float rowW = l.List.width, buttonW = t.rowButton * k, buttonH = Mathf.Max(MinTap, t.barHeight * k);
            l.RowHeight = Mathf.Max(t.rowHeight * k, buttonH + 2 * 10 * k);
            l.RowDelete = new Rect(rowW - inner - buttonW, (l.RowHeight - buttonH) / 2, buttonW, buttonH);
            l.RowWatch = new Rect(l.RowDelete.x - gap - buttonW, l.RowDelete.y, buttonW, buttonH);
            float textW = Mathf.Max(0, l.RowWatch.x - gap - inner), pad = 10 * k;
            l.RowTitle = new Rect(inner, pad, textW, 30 * k);
            l.RowSub = new Rect(inner, pad + 32 * k, textW, 26 * k);
            l.RowNote = new Rect(inner, pad + 60 * k, textW, 26 * k);
            l.RowHeight = Mathf.Max(l.RowHeight, l.RowNote.yMax + pad);
            return l;
        }
    }
}
