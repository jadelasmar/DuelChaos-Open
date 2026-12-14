using DuelChaos.Engine;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The card viewer (Docs/mockups/hover-viewer.png): chip, name, type line, picture, text and ATK | DEF of whatever the player points at.
    // It lives in the left column between the two life boxes, on every platform (one layout, 1280 x 720 units, Jad 2026-11-16) and is always there: a hover
    // (mouse) or a tap (touch) on any card or zone shows it, so its text is 18 units or more, a long effect text scrolls, and the picture sits left of the
    // ATK / DEF boxes, as large as the column allows, so the whole card fits in the 720 units of the canvas. The viewer is an opaque
    // panel (Ui.Panel Solid: nothing behind it shows through); an empty viewer is a panel with a hint in it, not a black block.
    // The viewer takes its WIDE form (Jad 2026-11-17, desktop and phone alike) whenever the column is tall enough for it: type icons and type line on top, a square
    // art box as wide as the panel, ATK and DEF side by side under the art, then the scrolling description. Every text in it is 18 units or more. The height
    // decides, not the platform: a desktop keeps a source chip row above the name; a phone's 720 units have no room for it, so there the name and the level diamonds
    // share the first row (Merged). Only a column too short even for that keeps the small form.
    public class CardViewerPanel
    {
        private readonly bool touch;
        private readonly float height, inner;
        // The wide form: its rows (units from the top of the panel). The chip and the level diamonds share the first row.
        private const float WideChipY = 10, WideChipHeight = 34, WideNameY = 50, WideNameHeight = 32, WideTypeY = 86, WideTypeHeight = 32, WideGap = 8, WideStatHeight = 36, StatPad = 8, StatGap = 6, IconShare = 0.7f, LineFactor = 1.25f;
        private const float MergedNameY = 10, MergedTypeY = 46, PipSize = 12, PipPitch = 14, MergedLevelShare = 0.4f;
        public readonly bool Wide;
        public readonly bool Merged;   // wide form without the chip row: the name and the level diamonds share the first row
        private const float NameMax = 26;
        private readonly float typeTop, typeLine;   // the type line's top and height
        private float nameExtra, typeExtra;   // wide form: the height a name or a type line of more lines than its row has pushes everything below down by (a text is never cut)
        private readonly float pad, artY, icon;   // copied from LayoutTuning when the viewer is built (Show runs on every hover: it never reads the asset)
        private UiTheme Theme => Ui.Theme;

        public readonly RectTransform Root;
        private readonly TextMeshProUGUI hint, caption, chipText, nameText, typeText, description, atkValue, defValue;
        private readonly Image chip, subtypeIcon, typeIcon, artBorder, artBackImage, artTileImage, artPictureImage, brackets;
        private readonly RectTransform levelRow, atkBox, defBox;
        private readonly Image atkBorder, atkFill, defBorder, defFill;
        private readonly TextMeshProUGUI atkLabel, defLabel;
        private readonly float artSize, statWidth, statHeight;   // the phone's picture and ATK / DEF boxes: they shrink with a narrow viewer
        private ScrollRect descriptionScroll;
        private Image fade;
        private readonly CardShine shine;
        private Card shownCard;   // the card the glow and the band last played for
        private float contentHeight, windowHeight;   // the text's height and its window's, set with the window in PlaceArt

        // x, y, width and height of the panel in its parent (top-left corner, y down).
        public CardViewerPanel(RectTransform parent, bool touch, float x, float y, float width, float height)
        {
            this.touch = touch;
            this.height = height;
            var tuning = LayoutTuning.Current;
            var col = tuning.leftColumn;
            var desk = tuning.desktop;
            pad = col.viewerPad;
            icon = col.viewerIcon;
            inner = width - 2 * pad;
            // The wide form needs the picture, the stat row and a few lines of text below the type line (a line is estimated as LineFactor x its size; a test measures the real one).
            float wideArt = inner * desk.viewerArtShare;
            int minLines = touch ? tuning.touch.viewerMinLines : desk.viewerMinLines;
            float below = wideArt + WideGap + WideStatHeight + WideGap + minLines * UiTheme.MinTextSize * LineFactor + pad;
            float wideTop = WideTypeY + WideTypeHeight + WideGap, mergedTop = MergedTypeY + WideTypeHeight + WideGap;
            Merged = height < wideTop + below && height >= mergedTop + below;
            Wide = Merged || height >= wideTop + below;
            if (Merged) wideTop = mergedTop;
            artY = Wide ? wideTop : col.viewerArtTop;
            artSize = Wide ? wideArt : inner * col.viewerArtShare;
            statWidth = (inner - (Wide ? WideGap : 8)) / 2;   // ATK on the left, DEF on the right, under the picture (Jad, 2026-11-18)
            statHeight = Wide ? WideStatHeight : Mathf.Min(col.viewerStatMax, (artSize - 8) / 2);
            typeTop = Merged ? MergedTypeY : Wide ? WideTypeY : 95;
            typeLine = Wide ? WideTypeHeight : 46;   // phone: two lines of the smallest text, centred on the icons, between the name and the level row
            if (Wide) icon = Mathf.Min(icon, WideTypeHeight) * IconShare;
            Root = Ui.Panel(parent, "CardViewer", PanelKind.Solid).rectTransform.At(x, y, width, height);

            caption = Ui.Text(Root, "Caption", "CARD VIEWER", Wide ? UiTheme.MinTextSize : 13, Theme.muted, Theme.bodyBold);
            caption.rectTransform.At(pad, 12, Wide ? 240 : 200, 28);
            caption.characterSpacing = Wide ? 4 : 8;
            hint = Ui.Text(Root, "Hint", touch ? "Tap a card or a zone to see it here." : "Hover a card or a zone to see it here.", 18, Theme.muted, Theme.bodyFont, TextAlignmentOptions.Center);
            hint.rectTransform.At(pad, 240, inner, 80);

            chip = Ui.Image(Root, "Chip", Theme.muted);
            chip.raycastTarget = false;
            chipText = Ui.Text(chip.transform, "Text", "", Wide ? UiTheme.MinTextSize : 11, Theme.bg, Theme.bodyBold, TextAlignmentOptions.Center);
            chipText.rectTransform.Fill();
            chipText.characterSpacing = Wide ? 2 : 5;
            chipText.textWrappingMode = TextWrappingModes.NoWrap;
            nameText = Ui.Text(Root, "Name", "", 23, Theme.text, Theme.displayFont);
            if (Wide)
            {
                nameText.rectTransform.At(pad, Merged ? MergedNameY : WideNameY, inner, WideNameHeight);   // one line: it shrinks to 18 units, then ends in an ellipsis
                nameText.overflowMode = TextOverflowModes.Overflow;   // sized by FitHeaderTexts: shrinks to 18 units, then wraps onto a second line
                nameText.fontSize = NameMax;
            }
            else
            {
                nameText.rectTransform.At(pad, 46, inner, 46);   // two lines at the smallest size: no name is cut off
                Ui.AutoSize(nameText, 14, 23);
            }
            subtypeIcon = Ui.Image(Root, "SubtypeIcon", Color.white);
            subtypeIcon.raycastTarget = false;
            typeIcon = Ui.Image(Root, "TypeIcon", Color.white);
            typeIcon.raycastTarget = false;
            typeText = Ui.Text(Root, "TypeLine", "", Wide ? UiTheme.MinTextSize : 12, Theme.muted, Theme.bodyBold, TextAlignmentOptions.MidlineLeft);
            typeText.characterSpacing = 0;   // (a narrow column needs every unit; a long line wraps onto a second one, it is never cut)
            levelRow = Ui.Rect(Root, "Levels");
            levelRow.At(pad, 142, inner, 16);   // its own line under the type line, which is long enough to reach the right edge (wide: right of the chip, see Show)
            var row = levelRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = Wide ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            row.spacing = 2;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            for (int i = 0; i < 12; i++)
            {
                var pip = Ui.Image(levelRow, "Pip", Color.white);
                pip.rectTransform.sizeDelta = new Vector2(12, 12);
                pip.raycastTarget = false;
            }

            // The picture box: a portrait rectangle with the card's own proportions (300 : 436). A card picture, a card back or a zone tile fills it
            // whole, never cropped; the description comes below it.
            artBorder = Ui.Panel(Root, "Art", PanelKind.Solid);
            artBorder.color = Theme.muted;
            artBorder.raycastTarget = false;
            var clip = Ui.Rect(artBorder.transform.Find("Fill"), "Clip").Fill();
            clip.gameObject.AddComponent<RectMask2D>();
            var artHint = Ui.Text(clip, "ArtHint", "CARD ART", Wide ? UiTheme.MinTextSize : 11, Theme.muted, Theme.bodyBold, TextAlignmentOptions.Center);
            artHint.rectTransform.Fill();
            artHint.characterSpacing = 6;
            artBackImage = Ui.Image(clip, "Back", Color.white, Theme.cardBack);
            artBackImage.rectTransform.Fill();
            artBackImage.preserveAspect = true;
            artBackImage.raycastTarget = false;
            artPictureImage = Ui.Image(clip, "Picture", Color.white);
            artPictureImage.rectTransform.Fill();
            artPictureImage.preserveAspect = true;
            artPictureImage.raycastTarget = false;
            artTileImage = Ui.Image(clip, "Tile", Color.white);
            artTileImage.rectTransform.Fill();
            artTileImage.preserveAspect = true;
            artTileImage.raycastTarget = false;
            brackets = Ui.Image(artBorder.transform, "Brackets", Color.white);
            brackets.rectTransform.Fill();
            brackets.raycastTarget = false;
            shine = new CardShine(artBorder.rectTransform, artBorder.transform.Find("Fill/DecorShadow").GetComponent<Image>(), popsCard: false);   // (the panel's own halo is the glow)

            description = MakeScrollingDescription();

            // ATK | DEF boxes (monsters only): side by side under the picture, ATK left and DEF right (placed with the picture in PlaceArt).
            atkBox = MakeStatBox("Atk", "ATK", pad, artY, statWidth, out atkBorder, out atkFill, out atkLabel, out atkValue);
            defBox = MakeStatBox("Def", "DEF", pad + statWidth + (Wide ? WideGap : 8), artY, statWidth, out defBorder, out defFill, out defLabel, out defValue);
            Show(null);
        }

        // The effect text of the phone's viewer: 18 units, as tall as it is, inside a masked scroll area (a long text scrolls; nothing runs while it rests).
        private TextMeshProUGUI MakeScrollingDescription()
        {
            var view = Ui.Rect(Root, "DescriptionView");
            view.gameObject.AddComponent<RectMask2D>();
            var catcher = Ui.Image(view, "Catcher", Color.clear);   // a raycast target, so a finger on the text scrolls it
            catcher.rectTransform.Fill();
            var text = Ui.Text(view, "Description", "", 18, Theme.text, Theme.bodyFont, TextAlignmentOptions.TopLeft);
            text.fontSize = 18;
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = Vector2.zero;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            descriptionScroll = view.gameObject.AddComponent<ScrollRect>();
            descriptionScroll.viewport = view;
            descriptionScroll.content = rt;
            descriptionScroll.horizontal = false;
            descriptionScroll.movementType = ScrollRect.MovementType.Clamped;
            descriptionScroll.scrollSensitivity = 40;

            // The scroll cue: the text fades out at the lower edge of its window. The fade is a sibling of the window (not
            // inside its mask), clear of the pointer, and shown only while there is text below the window.
            fade = Ui.Image(Root, "DescriptionFade", Theme.raised, UiSprites.FadeDown());
            fade.raycastTarget = false;
            descriptionScroll.onValueChanged.AddListener(OnDescriptionScrolled);
            return text;
        }

        private void OnDescriptionScrolled(Vector2 _) => UpdateMoreCue();

        private void UpdateMoreCue()
        {
            // The offset of the text (pivot at its top), not verticalNormalizedPosition: that one reads 0 until the layout has sized the text.
            float hidden = contentHeight - windowHeight;
            bool more = hidden > 0.5f && description.rectTransform.anchoredPosition.y < hidden - 0.5f;
            if (fade.gameObject.activeSelf != more)
            {
                fade.gameObject.SetActive(more);
            }
        }

        private RectTransform MakeStatBox(string name, string label, float x, float y, float w,
                                          out Image border, out Image fill, out TextMeshProUGUI labelText, out TextMeshProUGUI value)
        {
            float h = statHeight;
            border = Ui.Image(Root, name + "Box", Theme.muted);
            border.rectTransform.At(x, y, w, h);
            border.raycastTarget = false;
            fill = Ui.Image(border.transform, "Fill", Theme.bg);
            fill.rectTransform.Fill(2);
            fill.raycastTarget = false;
            if (Wide)
            {
                // The label, then the number; SizeStatBox wraps the box around both.
                labelText = Ui.Text(fill.transform, "Label", label, UiTheme.MinTextSize, Theme.muted, Theme.bodyBold, TextAlignmentOptions.MidlineLeft);
                labelText.characterSpacing = 2;
                labelText.textWrappingMode = TextWrappingModes.NoWrap;
                value = Ui.Text(fill.transform, "Value", "", 24, Theme.text, Theme.displayFont, TextAlignmentOptions.MidlineLeft);
                value.textWrappingMode = TextWrappingModes.NoWrap;
                return border.rectTransform;
            }
            labelText = Ui.Text(fill.transform, "Label", label, 10, Theme.muted, Theme.bodyBold, TextAlignmentOptions.Center);
            labelText.rectTransform.At(0, 1, w - 4, 22);
            labelText.characterSpacing = 2;
            value = Ui.Text(fill.transform, "Value", "", 30, Theme.text, Theme.displayFont, TextAlignmentOptions.Center);
            value.rectTransform.At(0, 22, w - 4, Mathf.Max(20, h - 24));
            value.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.AutoSize(value, 18, 30);
            return border.rectTransform;
        }

        // The wide form's box is as wide as its text ("ATK 1400") plus a little padding; the number is already set.
        private float SizeStatBox(RectTransform box, TextMeshProUGUI label, TextMeshProUGUI value)
        {
            float labelW = label.GetPreferredValues(label.text, 1000, 0).x, valueW = value.GetPreferredValues(value.text, 1000, 0).x;
            float w = StatPad + labelW + StatGap + valueW + StatPad + 4;
            float h = statHeight - 4;
            label.rectTransform.At(StatPad, 0, labelW, h);
            value.rectTransform.At(StatPad + labelW + StatGap, 0, valueW, h);
            return w;
        }

        // The picture box and the text below it. The text runs down to the ATK | DEF boxes, or to the bottom of the viewer when there are none (spells, traps).
        private void PlaceArt(bool statBoxes)
        {
            float pictureY = artY + nameExtra + typeExtra;
            artBorder.rectTransform.At(pad, pictureY, artSize, artSize);
            float top = pictureY + artSize + 10;
            if (Wide)
            {
                // The stat row under the picture (monsters), then the text; a spell or a trap has no stat row, so its text starts right under the picture.
                float statY = pictureY + artSize + WideGap;
                float atkW = SizeStatBox(atkBox, atkLabel, atkValue), defW = SizeStatBox(defBox, defLabel, defValue);
                atkBox.At(pad, statY, atkW, statHeight);
                defBox.At(pad + atkW + WideGap, statY, defW, statHeight);
                top = statBoxes ? statY + statHeight + WideGap : statY;
            }
            else if (statBoxes)
            {
                // The phone form: ATK | DEF in a row under the picture, half of the panel each (the column next to the picture is too narrow for two boxes).
                float statY = pictureY + artSize + 8;
                atkBox.At(pad, statY, statWidth, statHeight);
                defBox.At(pad + statWidth + 8, statY, statWidth, statHeight);
                top = statY + statHeight + 8;
            }
            // The window is a whole number of lines tall: the top of the text and its end (the content is whole lines too) never show half a line.
            float line = description.GetPreferredValues("A", inner, 0).y;
            float room = height - top - pad;
            windowHeight = line > 0 ? Mathf.Max(line, Mathf.Floor(room / line) * line) : room;
            ((RectTransform)description.transform.parent).At(pad, top, inner, windowHeight);
            description.rectTransform.anchoredPosition = Vector2.zero;   // a new card starts at the top of its text
            contentHeight = description.GetPreferredValues(description.text, inner, 0).y;
            // The fade is the whole cue: the last line of the window, so no label can stand on the text (a strip for one costs a line of the 5 the window keeps).
            float fadeHeight = Mathf.Min(windowHeight, Mathf.Max(line, UiTheme.MinTextSize));
            fade.rectTransform.At(pad, top + windowHeight - fadeHeight, inner, fadeHeight);
            UpdateMoreCue();
        }

        // Fills the viewer. null empties it but keeps the same layout: an empty picture box with the hint where the text goes
        // (hot-seat hand-over: the next player must not see what the previous one hovered).
        public void Show(ViewerInfo info)
        {
            bool any = info != null;
            hint.gameObject.SetActive(false);   // the hint now lives in the description
            caption.gameObject.SetActive(!any);
            foreach (var part in new Component[] { nameText, typeText, artBorder, description })
                part.gameObject.SetActive(true);
            chip.gameObject.SetActive(any && !Merged);
            subtypeIcon.gameObject.SetActive(false);
            typeIcon.gameObject.SetActive(false);
            levelRow.gameObject.SetActive(false);
            atkBox.gameObject.SetActive(false);
            defBox.gameObject.SetActive(false);
            nameExtra = typeExtra = 0;
            PlaceTypeLine(0, pad);
            if (!any)
            {
                nameText.text = typeText.text = "";
                artBorder.color = Theme.muted;
                brackets.sprite = Theme.brackets[(int)CardFrame.Token];
                brackets.gameObject.SetActive(true);
                artBackImage.gameObject.SetActive(false);
                artPictureImage.gameObject.SetActive(false);
                artTileImage.gameObject.SetActive(false);
                description.color = Theme.muted;
                description.text = hint.text;
                PlaceArt(false);
                shownCard = null;
                shine.Hide();
                return;
            }
            description.color = Theme.text;

            var card = info.Card;
            Color c1 = info.Accent, c2 = info.Accent, c3 = Theme.bg;
            CardFrame frame = CardFrame.Token;   // the grey brackets, for things that are not a card
            if (card != null)
            {
                frame = CardLayout.FrameOf(card);
                var palette = Theme.Layout.Get(frame);
                c1 = palette.C1; c2 = palette.C2; c3 = palette.C3;
            }

            chipText.text = info.Chip;
            chip.color = info.ChipColour;
            chip.rectTransform.At(pad, Wide ? WideChipY : 12, chipText.preferredWidth + 24, Wide ? WideChipHeight : 28);
            nameText.text = info.Name;
            typeText.text = info.TypeText.Replace(" / ", " / ").Replace(" · ", " · ");   // a separator never wraps alone
            float nameWidth = inner;
            if (Merged)
            {
                nameWidth = PlaceMergedHeader(card != null && card.Kind == CardKind.Monster ? card.Level : 0);
            }
            else if (Wide)
            {
                float chipRight = pad + chipText.preferredWidth + 24 + WideGap;   // the level diamonds fill the rest of the chip's row, flush right
                levelRow.At(chipRight, WideChipY + (WideChipHeight - 16) / 2f, Mathf.Max(0, pad + inner - chipRight), 16);
            }
            // The icons first: the type line's width, and so its lines, depend on them.
            var attributeIcon = card != null ? CardDatabase.GetIcon(CardText.AttributeIcon(card)) : null;
            var markIcon = card == null ? null : card.Kind == CardKind.QuickSpell ? Theme.iconQuick : card.Kind == CardKind.CounterTrap ? Theme.iconCounter : CardDatabase.GetIcon(CardText.TypeIcon(card));
            int icons = (attributeIcon != null ? 1 : 0) + (markIcon != null ? 1 : 0);
            float secondX = pad + (attributeIcon != null ? icon + 4 : 0);
            FitHeaderTexts(nameWidth, icons);
            PlaceTypeLine(icons, secondX);
            typeText.color = c1;
            artBorder.color = c2;
            brackets.sprite = Theme.brackets[(int)frame];
            description.text = info.Description;

            // Picture: the card's art (a placeholder for now), a card back, or the tile of an empty zone.
            artBackImage.gameObject.SetActive(info.Back);
            artBackImage.sprite = info.BackSprite != null ? info.BackSprite : Theme.cardBack;
            artPictureImage.gameObject.SetActive(info.Art != null);
            artPictureImage.sprite = info.Art;
            brackets.gameObject.SetActive(info.Art == null);   // the corner brackets would be drawn over a whole card picture
            if (card != null && card.Kind == CardKind.Monster)
            {
                atkValue.text = card.Attack.ToString();
                defValue.text = card.Defense.ToString();
            }
            PlaceArt(card != null && card.Kind == CardKind.Monster);
            // The same stage as the deck builder's details: the card's frame colour glows round the picture and a foil band crosses it, once, when ANOTHER card is shown.
            // (Hovering the same card again, or a zone, plays nothing. A card back or a tile glows in its accent, with no band.)
            if (card != shownCard)
            {
                shownCard = card;
                if (card != null) shine.Pick(Ui.WithAlpha(c1, 0.55f)); else shine.Hide();
            }
            artTileImage.gameObject.SetActive(!info.Back && card == null);
            if (info.Tile != null) artTileImage.sprite = info.Tile;

            if (card == null) return;

            // Icons on the left of the type line: the attribute first, then the monster type (Quick / Counter mark for those spells and traps);
            // level diamonds (monsters) on the right.
            subtypeIcon.gameObject.SetActive(attributeIcon != null);
            subtypeIcon.sprite = attributeIcon;
            subtypeIcon.color = Color.white;
            typeIcon.gameObject.SetActive(markIcon != null);
            typeIcon.sprite = markIcon;
            typeIcon.color = Color.white;   // (the Quick and Counter pictures are coloured art now, not tinted line icons)
            if (card.Kind == CardKind.Monster)
            {
                levelRow.gameObject.SetActive(true);
                for (int i = 0; i < levelRow.childCount; i++)
                {
                    var pip = levelRow.GetChild(i).GetComponent<Image>();
                    pip.sprite = Theme.levelPips[(int)frame];
                    pip.gameObject.SetActive(i < card.Level);
                }
                atkBox.gameObject.SetActive(true);
                defBox.gameObject.SetActive(true);
                atkValue.color = Ui.StatColour(card.Attack, card.PrintedAttack);   // blue above the printed number, red below it
                defValue.color = Ui.StatColour(card.Defense, card.PrintedDefense);
                atkBorder.color = defBorder.color = c2;
                atkFill.color = defFill.color = c3;
                atkLabel.color = defLabel.color = c1;
            }
        }

        // The first row without the chip: the name takes what the level diamonds leave. A high level squeezes the diamonds together (they overlap) so a long name keeps room.
        private float PlaceMergedHeader(int level)
        {
            float levelsWidth = 0, pitch = PipPitch;
            if (level > 0)
            {
                pitch = level > 1 ? Mathf.Min(PipPitch, (inner * MergedLevelShare - PipSize) / (level - 1)) : PipPitch;
                levelsWidth = PipSize + pitch * (level - 1);
            }
            levelRow.GetComponent<HorizontalLayoutGroup>().spacing = pitch - PipSize;
            levelRow.At(pad + inner - levelsWidth, MergedNameY + (WideNameHeight - PipSize) / 2f, levelsWidth, PipSize);
            return inner - (level > 0 ? levelsWidth + WideGap : 0);
        }

        // The name takes the largest size (18 to 26 units) that keeps it on one line; a name still too long at 18 wraps onto a second line (or a third) instead of being
        // cut, and so does a long type line: the room they need pushes the picture, the stat row and the text down (the description gives up a line).
        private void FitHeaderTexts(float nameWidth, int icons)
        {
            nameExtra = typeExtra = 0;
            if (!Wide) return;
            var nameRect = nameText.rectTransform;
            nameRect.At(pad, Merged ? MergedNameY : WideNameY, nameWidth, WideNameHeight);
            if (!string.IsNullOrEmpty(nameText.text))
            {
                nameText.fontSize = NameMax;
                float oneLine = nameText.GetPreferredValues(nameText.text, 100000, 0).x;
                float size = oneLine <= nameWidth ? NameMax : Mathf.Clamp(Mathf.Floor(NameMax * nameWidth / oneLine * 2) / 2, UiTheme.MinTextSize, NameMax);
                nameText.fontSize = size;
                nameExtra = ExtraLines(nameText, nameWidth, 1);
                nameRect.At(pad, Merged ? MergedNameY : WideNameY, nameWidth, WideNameHeight + nameExtra);
            }
            typeExtra = ExtraLines(typeText, inner - icons * (icon + 4), 1);
        }

        // The height of the lines of a text beyond the `rowLines` its row has.
        private static float ExtraLines(TextMeshProUGUI text, float width, int rowLines)
        {
            float line = text.GetPreferredValues("A", width, 0).y;
            if (line <= 0 || string.IsNullOrEmpty(text.text)) return 0;
            int lines = Mathf.RoundToInt(text.GetPreferredValues(text.text, width, 0).y / line);
            return Mathf.Max(0, lines - rowLines) * line;
        }

        // The type line: the icons (`icon` units each, drawn from a 256 px source; they are muddy below about 36 units) and the text after them.
        // `icons` = how many are shown, secondX = where the second icon stands.
        private void PlaceTypeLine(int icons, float secondX)
        {
            float top = typeTop + nameExtra, lineH = typeLine + typeExtra, iconY = Wide ? top + (typeLine - icon) / 2 : top;   // phone: the icons at the top, the text centred on them
            subtypeIcon.rectTransform.At(pad, iconY, icon, icon);
            typeIcon.rectTransform.At(secondX, iconY, icon, icon);
            float textX = pad + icons * (icon + 4);
            typeText.rectTransform.At(textX, Wide ? top : top + (icon - lineH) / 2, inner - (textX - pad), lineH);
        }
    }
}
