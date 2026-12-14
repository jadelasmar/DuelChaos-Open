using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The list of decks to choose from, as the LAN and online lobby show it: a panel over the screen with a title, one two-line row per
    // deck (name; "53 cards + 3 extra" or the first problem of a deck that cannot be played), and BACK. A deck that cannot be played is a disabled
    // row. The caller owns what a choice means: a tap on a row calls pick(index), BACK calls back().
    public sealed class DeckPickList
    {
        private readonly float rowGap;

        private readonly IReadOnlyList<PickEntry> entries;
        private readonly int selected;
        private readonly Action<int> pick;
        private readonly RectTransform panel, viewport, content;
        private readonly Button[] rowButtons;
        private readonly ButtonStyle[] rowStyles;
        private readonly float rowHeight, viewportHeight;

        public GameObject Panel => panel.gameObject;

        // root: the screen the panel covers. selected: the deck this seat plays now (outlined, and where the list opens).
        public DeckPickList(RectTransform root, MenuLayout size, UiTheme theme, string title, IReadOnlyList<PickEntry> entries, int selected, Action<int> pick, Action back)
        {
            this.entries = entries;
            this.selected = selected;
            this.pick = pick;
            var tuning = LayoutTuning.Current.lobby;
            rowHeight = tuning.pickRowHeight;
            rowGap = tuning.pickRowGap;

            float pad = size.Padding, gap = size.Gap, width = 2 * size.ButtonWidth + size.ColumnGap, button = size.ButtonHeight;
            float panelW = width + 2 * pad, panelH = root.rect.height - 2 * pad;
            panel = Ui.Panel(root, "PickList", PanelKind.Glass).rectTransform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(Mathf.Min(panelW, root.rect.width - 2 * pad), panelH);
            var inner = Ui.Rect(panel, "Content").Fill(size.Gap);
            float w = inner.rect.width, h = inner.rect.height, titleH = size.LineHeight(size.Heading);

            var titleText = Ui.Text(inner, "PickListTitle", title, size.Heading, theme.text, theme.headingFont, TextAlignmentOptions.MidlineLeft);
            titleText.textWrappingMode = TextWrappingModes.NoWrap;
            titleText.rectTransform.At(0, 0, w, titleH);

            viewportHeight = h - titleH - gap - button - gap;
            viewport = Ui.Rect(inner, "PickViewport").At(0, titleH + gap, w, viewportHeight);
            Ui.Image(viewport, "Hit", Color.clear).rectTransform.Fill();
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Ui.Rect(viewport, "PickContent");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;

            rowButtons = new Button[entries.Count];
            rowStyles = new ButtonStyle[entries.Count];
            float pitch = rowHeight + rowGap, inset = size.Gap;
            for (int i = 0; i < entries.Count; i++)
            {
                int entry = i;
                var e = entries[i];
                rowButtons[i] = Ui.Button(content, "PickRow_" + i, "", ButtonStyle.Neutral, () => this.pick(entry), size.ButtonLabel);
                ((RectTransform)rowButtons[i].transform).At(0, i * pitch, w, rowHeight);
                rowButtons[i].GetComponentInChildren<TextMeshProUGUI>().gameObject.SetActive(false);   // (the row draws its own two lines)
                float textX = inset + Cover(rowButtons[i].transform, e.Deck, rowHeight, inset, theme);   // the cover card takes the left end, the words start after it
                var name = Ui.Text(rowButtons[i].transform, "PickRowName_" + i, e.Deck.name, size.Body, e.Valid ? theme.text : theme.muted, theme.bodyBold, TextAlignmentOptions.MidlineLeft);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                name.rectTransform.At(textX, 6, w - textX - inset, rowHeight / 2 - 6);
                var note = Ui.Text(rowButtons[i].transform, "PickRowNote_" + i, e.Note, size.Note, e.Valid ? theme.muted : theme.danger, theme.bodyFont, TextAlignmentOptions.MidlineLeft);
                note.textWrappingMode = TextWrappingModes.NoWrap;
                note.overflowMode = TextOverflowModes.Ellipsis;
                note.rectTransform.At(textX, rowHeight / 2, w - textX - inset, rowHeight / 2 - 6);
                rowStyles[i] = ButtonStyle.Neutral;
                StyleRow(i);
            }
            content.sizeDelta = new Vector2(0, entries.Count * pitch - rowGap);
            EnsureVisible();

            var backButton = Ui.Button(inner, "PickListBack", "BACK", ButtonStyle.Neutral, () => back(), size.ButtonLabel).AsCancel();
            ((RectTransform)backButton.transform).At(0, h - button, Mathf.Min(w, size.ButtonWidth), button);
            foreach (var selectable in panel.GetComponentsInChildren<Selectable>(true))
                selectable.navigation = new Navigation { mode = Navigation.Mode.None };   // (the screen handles its own keys)
        }

        // The deck's cover: its first card with a picture on a sleeve (a rounded slot a few units bigger, with a rim), at the left end of a row. Returns the room it takes
        // (0 when the deck has no picture to show: the words then start where they always did).
        private static float Cover(Transform row, SavedDeck deck, float rowHeight, float inset, UiTheme theme)
        {
            Sprite sprite = null;
            foreach (string code in deck.main)
            {
                sprite = CardPictures.Full(CardDatabase.Find(code));
                if (sprite != null) break;
            }
            if (sprite == null) return 0;
            float h = rowHeight - 16, w = h * 200f / 290f;
            var sleeve = Ui.Image(row, "DecorSleeve", theme.well, UiSprites.Solid(6));
            sleeve.type = Image.Type.Sliced; sleeve.raycastTarget = false;
            sleeve.rectTransform.At(inset - 3, 5, w + 6, h + 6);
            Elevation.Rim(sleeve.rectTransform, 6);
            var cover = Ui.Image(row, "DecorCover", Color.white, sprite);
            cover.raycastTarget = false;
            cover.rectTransform.At(inset, 8, w, h);
            return w + 12;
        }

        // Disabled = a deck that cannot be played; outline = the deck this seat plays now.
        private void StyleRow(int i)
        {
            var wanted = !entries[i].Valid ? ButtonStyle.Disabled : i == selected ? ButtonStyle.Secondary : ButtonStyle.Neutral;
            if (rowStyles[i] == wanted) return;
            rowStyles[i] = wanted;
            Ui.Restyle(rowButtons[i], wanted);
        }

        // The list opens scrolled to the deck this seat plays now.
        private void EnsureVisible()
        {
            float pitch = rowHeight + rowGap, top = selected * pitch, bottom = top + rowHeight, offset = content.anchoredPosition.y;
            if (top < offset) offset = top;
            else if (bottom > offset + viewportHeight) offset = bottom - viewportHeight;
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, Mathf.Max(0, content.sizeDelta.y - viewportHeight)));
        }
    }
}
