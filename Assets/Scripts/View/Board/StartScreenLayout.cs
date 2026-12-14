using System;
using UnityEngine;

namespace DuelChaos.View
{
    // Where everything on the main menu lies: rects only, no Unity objects, so the tests can try any screen shape.
    // All rects are in the screen's own units with the origin at the TOP-LEFT and y down (what Ui.At takes), inside 0..width and 0..height.
    //
    // The design is made in dp. A wide screen (width >= height) is designed on 1280 x 720 and a portrait one on 390 wide; K is the canvas units of one dp,
    // so the same numbers fit every shape. The layout is computed from the safe area, so a notch never cuts anything.
    public sealed class StartScreenLayout
    {
        public const float WideW = 1280, WideH = 720, PortraitW = 390;
        public static float MinEntryHeight => LayoutTuning.Current.mainMenu.minEntryHeight;   // dp: the smallest tap target the layout may shrink an entry to
        public const float MinTableWidth = 200;   // dp: a room right of the entries narrower than this gets no table picture

        // The two words of the wordmark, DUEL | CHAOS, and the mark between them (the rift line and the two crossing bars), as wide as this part of the wordmark size.
        public const string FirstWord = "DUEL", SecondWord = "CHAOS";
        public const float MarkWidth = 0.6f;

        public bool Portrait;
        public float K;                                    // canvas units per dp
        public Rect First, Mark, Second, Wordmark, Tagline;  // the logo
        public Rect[] Entries;                             // the main entries, then the dev ones (slim)
        public Rect DevLabel;                              // empty when there are no dev entries
        public Rect Table;                                 // the faint table picture
        public Rect Footer, FooterText;
        public int DescriptionLines;
        public float WordmarkSize, EntryHeight, TitleSize, DescriptionSize, TagSize, FooterSize, DevHeight, TaglineSize, DevLabelSize, DevTitleSize;
        public int MainCount;

        // How far an entry's text and icon keep from the left edge: the chamfer of its corner and a margin (canvas units).
        public float Cut => Mathf.Max(8, Mathf.Min(Mathf.Round(UiTheme.ChamferCard * K * 0.75f), EntryHeight / 3));

        // width x height = the safe area; mainCount entries of full size, devCount slim ones; textWidth(word, size) = the width of a word of the wordmark.
        // minText: the least a text may be in canvas units (18 on a phone in landscape, where a unit is about half a dp; 0 elsewhere).
        public static StartScreenLayout Make(float width, float height, int mainCount, int devCount, Func<string, float, float> textWidth, float minText = 0)
        {
            var l = new StartScreenLayout { MainCount = mainCount, Portrait = width < height };
            float baseK = l.Portrait ? width / PortraitW : Mathf.Min(width / WideW, height / WideH);
            var t = LayoutTuning.Current.mainMenu;

            float footerH = (l.Portrait ? t.footerHeightPortrait : t.footerHeight) * baseK;
            l.Footer = new Rect(0, height - footerH, width, footerH);
            l.FooterSize = Mathf.Max(16 * baseK, minText);
            l.FooterText = new Rect(24 * baseK, l.Footer.y, width - 48 * baseK, footerH);

            // The column (logo, entries, dev rows) grows as one page when the screen has room: the same PageScale as the other menu pages. k = canvas units per dp of the column.
            float k = baseK * ColumnGrow(l.Portrait, width, l.Footer.y, mainCount, devCount, minText, baseK, t);
            l.K = k;

            // minText 0 (tests only) keeps the old narrower landscape entry; the game always passes the 18-unit minimum.
            float entryW = (l.Portrait ? t.entryWidthPortrait : minText > 0 ? t.entryWidth : 470) * k, gap = t.entryGap * k, devGap = t.devGap * k;
            float leftMargin = t.leftMargin * baseK;
            entryW = Mathf.Min(entryW, width - (l.Portrait ? 2 * 24 * baseK : leftMargin + 24 * baseK));   // a tuned width never leaves the screen (inert at the defaults)
            float margin = l.Portrait ? (width - entryW) / 2 : leftMargin;

            // The logo: a wordmark of 56 dp on a wide screen, 44 on a portrait one, never wider than its column.
            float logoColumn = t.logoColumn * k;
            float column = l.Portrait ? width - 2 * 24 * baseK : logoColumn;
            float want = (l.Portrait ? t.wordmarkPortrait : t.wordmark) * k;
            float size = want;
            for (; size > 22; size -= 2)
            {
                float w = Mathf.Ceil(textWidth(FirstWord, size)) + Mathf.Ceil(textWidth(SecondWord, size)) + size * MarkWidth;
                if (w <= column) break;
            }
            l.WordmarkSize = size;
            float wordH = Mathf.Ceil(size * 1.3f), tagH = Mathf.Ceil(Mathf.Max(18 * k, minText) * 1.3f), top = t.top * k;
            float firstW = Mathf.Ceil(textWidth(FirstWord, size)), secondW = Mathf.Ceil(textWidth(SecondWord, size)), markW = size * MarkWidth, total = firstW + markW + secondW;
            float x0 = l.Portrait ? (width - total) / 2 : margin;
            l.First = new Rect(x0, top, firstW, wordH);
            l.Mark = new Rect(l.First.xMax, top, markW, wordH);
            l.Second = new Rect(l.Mark.xMax, top, secondW, wordH);
            l.Wordmark = new Rect(x0, top, total, wordH);
            float tagW = l.Portrait ? width - 2 * 24 * baseK : logoColumn;
            l.Tagline = new Rect(l.Portrait ? 24 * baseK : margin, top + wordH + 4 * k, tagW, tagH);

            // The entries: as tall as the room allows, between 48 dp and the design height.
            float listTop = l.Tagline.yMax + t.listGap * k, listBottom = l.Footer.y - 12 * k;
            l.DevHeight = t.devHeight * k;
            float devBlock = devCount > 0 ? 14 * k + 16 * k + 6 * k + Mathf.Ceil(devCount / 2f) * l.DevHeight + (Mathf.Ceil(devCount / 2f) - 1) * devGap : 0;
            float nominal = (l.Portrait ? t.entryHeightPortrait : t.entryHeight) * k, room = listBottom - listTop - devBlock - Mathf.Max(0, mainCount - 1) * gap;
            float h = mainCount == 0 ? nominal : Mathf.Clamp(room / mainCount, t.minEntryHeight * k, nominal);
            // Tuned sizes whose minimum does not fit the room shrink together (the safe area comes before the tap minimum; inert at the defaults).
            float needed = devBlock + mainCount * h + Mathf.Max(0, mainCount - 1) * gap, fit = needed > listBottom - listTop && needed > 0 ? (listBottom - listTop) / needed : 1;
            h *= fit; gap *= fit; devGap *= fit; l.DevHeight *= fit;
            l.EntryHeight = h;
            LayoutTuning.Report("mainMenu.entryHeight", h / k);
            LayoutTuning.Report("mainMenu.entryWidth", entryW / k);
            LayoutTuning.Report("mainMenu.wordmark", size / k);
            l.DescriptionSize = Mathf.Max(Mathf.Max(13, t.descriptionSize * Mathf.Min(1, h / (t.entryHeight * k))) * k, minText);
            // A portrait entry is narrow, so its description may take two lines when the entry is tall enough for them and a title of at least 18 dp.
            float descLine = Mathf.Ceil(l.DescriptionSize * 1.25f), titleFits = (h - 2 * descLine - 8 * k) / 1.1f;
            l.DescriptionLines = l.Portrait && titleFits >= 18 * k ? 2 : 1;
            l.TitleSize = l.Portrait && l.DescriptionLines == 2 ? Mathf.Min(t.entryTitleSize * k, titleFits) : t.entryTitleSize * k * Mathf.Min(1, h / (t.entryHeight * k));
            l.TagSize = Mathf.Max(13 * k, minText);
            l.TaglineSize = Mathf.Max(18 * k, minText);
            l.DevLabelSize = Mathf.Max(13 * k, minText);
            l.DevTitleSize = Mathf.Max(15 * k, minText);

            l.Entries = new Rect[mainCount + devCount];
            float y = listTop;
            for (int i = 0; i < mainCount; i++, y += h + gap) l.Entries[i] = new Rect(margin, y, entryW, h);
            y += -gap;
            if (devCount > 0)
            {
                y += 14 * k * fit;
                l.DevLabel = new Rect(margin, y, entryW, 16 * k * fit);
                y += 16 * k * fit + 6 * k * fit;
                float half = (entryW - devGap) / 2;
                for (int i = 0; i < devCount; i++)
                    l.Entries[mainCount + i] = new Rect(margin + (i % 2) * (half + devGap), y + (i / 2) * (l.DevHeight + devGap), half, l.DevHeight);
            }

            // The board art: the whole room right of the entries, above the footer (it fits itself into it). Where the room is too narrow (a portrait screen) there is
            // none (an empty rect).
            float entriesRight = 0;
            foreach (var entry in l.Entries) entriesRight = Mathf.Max(entriesRight, entry.xMax);
            var room2 = new Rect(entriesRight + 24 * baseK, 0, width - entriesRight - 48 * baseK, l.Footer.y);
            l.Table = l.Portrait || room2.width < MinTableWidth * baseK ? Rect.zero : room2;
            return l;
        }

        // The factor the column grows by: the natural column (logo, tagline, entries, dev block at their design sizes) against the room it may take (its share of the
        // width, the height above the footer). Never below 1 (a column that does not fit shrinks through the entry minimum, as before).
        private static float ColumnGrow(bool portrait, float width, float footerTop, int mainCount, int devCount, float minText, float baseK, LayoutTuning.MainMenuGroup t)
        {
            float wordH = Mathf.Ceil((portrait ? t.wordmarkPortrait : t.wordmark) * 1.3f), tagH = Mathf.Ceil(Mathf.Max(18, minText / baseK) * 1.3f);
            float entryH = portrait ? t.entryHeightPortrait : t.entryHeight;
            float dev = devCount > 0 ? 36 + Mathf.Ceil(devCount / 2f) * t.devHeight + (Mathf.Ceil(devCount / 2f) - 1) * t.devGap : 0;
            float natH = (t.top + wordH + 4 + tagH + t.listGap + mainCount * entryH + Mathf.Max(0, mainCount - 1) * t.entryGap + dev + 12) * baseK;
            float natW = portrait ? width : (t.leftMargin + (minText > 0 ? t.entryWidth : 470)) * baseK;
            float availW = portrait ? width : width * t.columnShare;
            return PageScale.Fit(availW, footerTop, natW, natH, t.pageScaleMax);
        }
    }
}
