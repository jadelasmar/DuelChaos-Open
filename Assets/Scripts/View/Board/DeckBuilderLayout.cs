using UnityEngine;

namespace DuelChaos.View
{
    // Where everything on the deck builder lies: rects only, no Unity objects, so the tests can try any screen shape. A top bar and
    // two panels side by side, designed on 1280 x 720 (K = canvas units per design unit): the DECK as a grid of cards on the left (its facts, the one filter bar, the
    // grid of the deck and its vaults) and the selected card on the right. One layout for every platform since 2026-11-16.
    // Panel rects are in the screen's units with the origin at the TOP-LEFT (y down); every rect inside a panel is relative to that panel.
    public sealed class DeckBuilderLayout
    {
        public const float DesignW = 1280, DesignH = 720;   // the design reference, not a tuning
        public const float MinTap = 48;   // the least a tap target may be, in canvas units: never scaled down by K (K is under 1 only when a pure test feeds raw pixels)
        private static float Tap(float design, float k) => Mathf.Max(MinTap, design * k);
        // How far the surplus of a wide screen may widen the biggest card cell, in design units (from LayoutTuning).
        public static float MaxCell => LayoutTuning.Current.deckBuilder.maxCell;

        public float K;
        public int GridColumns;
        public float MinText = 18;   // the smallest text a label may have
        public float ListRow, ListFont;   // one line of a drop-down list: its height and text, in design units (times K)
        public Rect TopBar, DeckPanel, DetailsPanel;

        // The notice line under the top bar (a deck file that could not be read); an empty rect when there is none. Its close button is at the right end.
        public Rect Notice, NoticeClose;

        // The top bar (relative to the screen).
        public Rect MenuButton, Title, DeckDropdown, MainChip, ExtraChip, LegalChip, Undo, Copy, Paste, Delete, Saved;

        // The deck panel: the header (the count and its facts), the filter bar and the grid viewport.
        public Rect BigCount, Breakdown, ExtraLine, ReasonLine;
        public Rect Search, Showing, SortDrop, Clear, LevelDrop, AttributeDrop, TypeDrop, AttackDrop, GridViewport;
        public Rect[] Chips = new Rect[5];

        // A card cell of the grid (relative to the grid viewport), a group header and the minus / plus on a card.
        public float CellWidth, CellHeight, CellGap, GridX, CardWidth, CardHeight, NameHeight, StatusHeight, HeaderHeight, ActionSize, LevelCell;

        // The details panel.
        public Rect DetailCard, DetailName, DetailChips, DetailText, DetailCopies, RemoveButton, AddButton;

        public Rect Dim(float x, float y, float w, float h) => new Rect(x * K, y * K, w * K, h * K);

        // The deck-first builder (Jad, 2026-11-22). The top bar is the PC's (Back, the deck, the card count, then Undo, Copy code, Paste code, Delete and Saved from the
        // right). Under it the deck panel takes the room the card preview leaves: the header (the big count, Monsters / Spells / Traps, the extra deck, why the deck is
        // not legal), the filter bar (the search, "Showing n of m", Sort, Clear; then the kind chips, Level, Attribute, Monster type and ATK,
        // which wrap to a second row when the room is short), and the grid of cards, as many across as fit. Text 18 or more, every tap target 48 or more.
        public static DeckBuilderLayout Make(float width, float height, bool notice = false)
        {
            var t = LayoutTuning.Current.deckBuilder;   // read once per pass
            var l = new DeckBuilderLayout { K = Mathf.Min(width / DesignW, height / DesignH), MinText = 18, ListRow = t.listRow, ListFont = t.listFont };
            float k = l.K, m = t.margin * k, inner = t.inner * k, gap = t.gap * k, barY = t.barY * k, barH = Tap(t.barHeight, k);
            l.TopBar = new Rect(m, barY, width - 2 * m, barH);
            float x = l.TopBar.x;
            l.MenuButton = Piece(ref x, barY, t.menuButton, t.barHeight, gap, k);
            l.DeckDropdown = Piece(ref x, barY, t.deckDropdown, t.barHeight, gap, k);
            l.MainChip = Piece(ref x, barY, t.mainChip, t.barHeight, gap, k);
            float right = l.TopBar.xMax;
            l.Saved = FromRight(ref right, barY, t.saved, t.barHeight, gap, k);
            l.Delete = FromRight(ref right, barY, t.delete, t.barHeight, gap, k);
            l.Paste = FromRight(ref right, barY, t.paste, t.barHeight, gap, k);
            l.Copy = FromRight(ref right, barY, t.copy, t.barHeight, gap, k);
            l.Undo = FromRight(ref right, barY, t.undo, t.barHeight, gap, k);
            // (Title, Extra chip and Legal chip are not shown: the counter turns red when the deck is not legal, the reason stands in the deck panel)
            l.Title = l.ExtraChip = l.LegalChip = new Rect(0, 0, 0, 0);

            // (the line keeps a full tap height on a narrow screen, where k shrinks the tuned height: the panels start below it)
            float noticeH = notice ? Mathf.Max(t.noticeHeight * k, Tap(t.noticeLine, k) + gap) : 0;
            if (notice)
            {
                l.Notice = new Rect(l.TopBar.x, barY + barH + gap, l.TopBar.width - Tap(t.noticeClose, k) - gap, Tap(t.noticeLine, k));
                l.NoticeClose = new Rect(l.TopBar.xMax - Tap(t.noticeClose, k), l.Notice.y, Tap(t.noticeClose, k), Tap(t.noticeLine, k));
            }
            float panelsY = barY + barH + gap + noticeH, panelsH = height - m - panelsY;

            // The widths: the preview keeps its width (308) and the deck panel takes everything else, as far as eight cells of the widest size need; on a wider screen
            // the preview grows (up to 360) and what is still left sits as an equal margin at both ends.
            float panelGap = t.panelGap * k, avail = width - 2 * m - panelGap;
            float detailsW = Mathf.Min(t.detailsWidth * k, avail * 0.45f);   // (the cap only acts on an extreme tuning)
            float mainW = Mathf.Min(avail - detailsW, t.maxColumns * t.maxCell * k + (t.maxColumns - 1) * gap + 2 * inner);
            detailsW = Mathf.Min(t.detailsMaxWidth * k, avail - mainW);
            LayoutTuning.Report("deckBuilder.detailsWidth", detailsW / k);
            float x0 = m + (avail - mainW - detailsW) / 2;
            l.DeckPanel = new Rect(x0, panelsY, mainW, panelsH);
            l.DetailsPanel = new Rect(l.DeckPanel.xMax + panelGap, panelsY, detailsW, panelsH);

            // The deck panel. The header: the big count at the left, its facts to the right.
            float w = mainW - 2 * inner, headerH = t.headerHeight * k, line = t.headerLine * k, factsX = inner + t.bigCountWidth * k, factsW = Mathf.Max(0, inner + w - factsX);
            float step = line + 2 * k;
            l.BigCount = new Rect(inner, inner, t.bigCountWidth * k, headerH);
            l.Breakdown = new Rect(factsX, inner, factsW, line);
            l.ExtraLine = new Rect(factsX, inner + step, factsW, line);
            l.ReasonLine = new Rect(factsX, inner + 2 * step, factsW, line);

            // The filter bar: the search, "Showing n of m", Sort and Clear on one row; the chips and the other drop-downs flow under it.
            float fy = inner + headerH + gap, searchH = Tap(t.searchHeight, k), chipH = Tap(t.chipHeight, k);
            float clearW = t.clearWidth * k, sortW = t.sortWidth * k, showW = t.showingWidth * k;
            l.Clear = new Rect(inner + w - clearW, fy, clearW, searchH);
            l.SortDrop = new Rect(l.Clear.x - gap - sortW, fy, sortW, searchH);
            l.Showing = new Rect(l.SortDrop.x - gap - showW, fy, showW, searchH);
            l.Search = new Rect(inner, fy, Mathf.Max(0, l.Showing.x - gap - inner), searchH);
            float py = fy + searchH + gap, cx = inner, chipGap = t.chipGap * k;
            for (int i = 0; i < l.Chips.Length; i++) l.Chips[i] = Flow(ref cx, ref py, inner, w, t.chipWidths[i] * k, chipH, chipGap, gap);
            l.LevelDrop = Flow(ref cx, ref py, inner, w, t.levelWidth * k, chipH, chipGap, gap);
            l.AttributeDrop = Flow(ref cx, ref py, inner, w, t.attributeWidth * k, chipH, chipGap, gap);
            l.TypeDrop = Flow(ref cx, ref py, inner, w, t.typeWidth * k, chipH, chipGap, gap);
            l.AttackDrop = Flow(ref cx, ref py, inner, w, t.attackWidth * k, chipH, chipGap, gap);
            py += chipH + gap;
            py = Mathf.Min(py, panelsH - inner);
            l.GridViewport = new Rect(inner, py, w, Mathf.Max(0, panelsH - inner - py));

            // The cards: as many across as fit, never fewer than two, the surplus of a wide panel as an equal margin at both ends.
            int columns = Mathf.Clamp(Mathf.FloorToInt((w + gap) / (t.minCell * k + gap)), 2, t.maxColumns);
            float cell = Mathf.Min(t.maxCell * k, (w - (columns - 1) * gap) / columns);
            l.GridColumns = columns; l.CellWidth = cell; l.CellGap = gap;
            l.GridX = (w - (columns * cell + (columns - 1) * gap)) / 2;
            LayoutTuning.Report("deckBuilder.maxCell", cell / k);
            l.CardWidth = cell * t.cardShare; l.CardHeight = l.CardWidth * 140 / 96;   // (96 x 140 in a 112 cell, as the PC's)
            l.NameHeight = 2 * t.nameHeight * k; l.StatusHeight = t.statusHeight * k;   // (a name takes two lines before it is cut)
            l.CellHeight = l.CardHeight + 4 * k + l.NameHeight + l.StatusHeight + 8 * k;
            l.HeaderHeight = Tap(t.groupHeader, k); l.ActionSize = Tap(t.cellAction, k); l.LevelCell = Tap(t.levelCell, k);

            // The preview (the DetailsPanel, right of the deck): the card, the name, the chips, the text, the copies line and Remove / Add under it.
            float dw = detailsW - 2 * inner, cardW = Mathf.Min(t.previewCard * k, dw - 2 * 16 * k), bottom = l.DetailsPanel.height - inner, actionH = Tap(t.actionHeight, k);
            LayoutTuning.Report("deckBuilder.previewCard", cardW / k);
            l.DetailCard = new Rect(inner + (dw - cardW) / 2, inner + 8 * k, cardW, cardW * t.previewAspect);
            float dty = l.DetailCard.yMax + 12 * k;
            l.DetailName = new Rect(inner, dty, dw, 32 * k);
            l.DetailChips = new Rect(inner, dty + 36 * k, dw, 32 * k);
            l.RemoveButton = new Rect(inner, bottom - actionH, (dw - gap) / 2, actionH);
            l.AddButton = new Rect(inner + (dw + gap) / 2, bottom - actionH, (dw - gap) / 2, actionH);
            l.DetailCopies = new Rect(inner, bottom - actionH - gap - 46 * k, dw, 46 * k);   // two lines: a refusal ("3 copies max...") wraps, it is never cut
            float textY = l.DetailChips.yMax + gap;
            l.DetailText = new Rect(inner, textY, dw, Mathf.Max(20 * k, l.DetailCopies.y - 6 * k - textY));
            return l;
        }

        // The next item of a row of filters: it starts a new row when it does not fit in the rest of this one.
        private static Rect Flow(ref float x, ref float y, float left, float rowWidth, float itemWidth, float height, float gap, float rowGap)
        {
            itemWidth = Mathf.Min(itemWidth, rowWidth);
            if (x > left && x + itemWidth > left + rowWidth + 0.01f) { x = left; y += height + rowGap; }
            var r = new Rect(x, y, itemWidth, height);
            x += itemWidth + gap;
            return r;
        }

        private static Rect Piece(ref float x, float y, float w, float h, float gap, float k)
        {
            var r = new Rect(x, y, w * k, h * k);
            x += w * k + gap;
            return r;
        }

        private static Rect FromRight(ref float right, float y, float w, float h, float gap, float k)
        {
            var r = new Rect(right - w * k, y, w * k, h * k);
            right -= w * k + gap;
            return r;
        }
    }
}
