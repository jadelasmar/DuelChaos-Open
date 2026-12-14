using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // The details panel (a phone has it too, right of the deck: the card preview): the selected card large and lifted (an orange outline, a glow, a solid lower edge), its name, three chips (kind, level, attribute), its
    // whole text, how many copies are in the deck, and Remove / Add.
    public sealed partial class DeckBuilderView
    {
        internal static readonly string[] Marks = { "M", "S", "T" };   // what a card without a picture shows: Monster, Spell, Trap

        private RectTransform detailsPanel, textContent;
        private Image detailFace, detailThumb;
        private TextMeshProUGUI detailMark, detailName, detailText, detailCopies;
        private readonly Image[] chipBox = new Image[3];
        private readonly TextMeshProUGUI[] chipText = new TextMeshProUGUI[3];
        private Button removeButton, addButton;
        private ScrollRect textScroll;
        private Image detailStage;
        private CardShine shine;
        private string shownCode;   // the card the pop and the band last played for

        public TextMeshProUGUI DetailName => detailName;
        public TextMeshProUGUI DetailCopies => detailCopies;
        public Image DetailAttributeIcon => detailAttribute;
        public Image DetailTypeIcon => detailType;
        private Image detailAttribute, detailType;
        public const float IconSize = 28;   // the attribute and type icons of the details (units of the layout: times k)

        public Button AddButton => addButton;
        public Button RemoveButton => removeButton;

        private void BuildDetails()
        {
            detailsPanel = Panel("DetailsPanel", layout.DetailsPanel);
            var card = layout.DetailCard;
            // The stage: a radial light in the card's frame colour (kept inside the panel), the glow round the card, and its soft shadow. All of it is Decor.
            var panelSize = layout.DetailsPanel;
            float stageW = Mathf.Min(card.width * 1.6f, panelSize.width), stageH = Mathf.Min(card.height * 1.3f, panelSize.height);
            detailStage = Ui.Image(detailsPanel, "DecorStage", Color.clear, UiSprites.StageGlow());
            detailStage.raycastTarget = false;
            detailStage.rectTransform.At(Mathf.Max(0, card.center.x - stageW / 2), Mathf.Max(0, card.center.y - stageH / 2), stageW, stageH);
            var glow = Ui.Image(detailsPanel, "DecorGlow", Color.clear, MenuSprites.Soft(8, (int)(22 * k)));
            glow.type = Image.Type.Sliced; glow.raycastTarget = false;
            glow.rectTransform.At(card.x - 22 * k, card.y - 22 * k, card.width + 44 * k, card.height + 44 * k);
            Elevation.Shadow(detailsPanel, "DecorCardShadow", card, 8, 8 * k, 1.35f);
            detailFace = Ui.Image(detailsPanel, "CardFace", theme.panel, UiSprites.Solid(8));
            detailFace.type = Image.Type.Sliced; detailFace.raycastTarget = false;
            Place(detailFace.rectTransform, card);
            var faceRect = detailFace.rectTransform;   // (it pops about its middle, so the pivot moves there; the rect stays where it was)
            faceRect.pivot = new Vector2(0.5f, 0.5f);
            faceRect.anchoredPosition += new Vector2(card.width / 2, -card.height / 2);
            detailMark = Label(detailFace.transform, "Mark", "", 70 * k, Ui.WithAlpha(theme.text, 0.6f), theme.displayFont, TextAlignmentOptions.Center, new Rect(0, 0, card.width, card.height));
            detailThumb = Ui.Image(detailFace.transform, "Thumb", Color.white);
            detailThumb.raycastTarget = false;
            detailThumb.rectTransform.Fill();
            var ring = Ui.Image(detailFace.transform, "Outline", theme.focus, UiSprites.Ring(8));
            ring.type = Image.Type.Sliced; ring.raycastTarget = false;
            ring.rectTransform.Fill(-1);
            shine = new CardShine(faceRect, glow);
            if (!HudView.Compact)   // a mouse over the card plays the band again (a finger has no hover)
            {
                detailFace.raycastTarget = true;
                detailFace.gameObject.AddComponent<Clickable>().HoverStart = shine.Play;
            }

            detailName = Label(detailsPanel, "CardName", "", 22 * k, theme.text, theme.headingFont, TextAlignmentOptions.MidlineLeft, layout.DetailName);
            detailName.enableAutoSizing = true;
            detailName.fontSizeMin = Mathf.Max(14 * k, layout.MinText); detailName.fontSizeMax = Mathf.Max(22 * k, layout.MinText);   // (18 on a phone: a long name is cut with an ellipsis, not shrunk)
            detailName.overflowMode = TextOverflowModes.Ellipsis;
            detailAttribute = Ui.Image(detailsPanel, "DetailAttribute", Color.white);
            detailType = Ui.Image(detailsPanel, "DetailType", Color.white);
            foreach (var icon in new[] { detailAttribute, detailType }) { icon.raycastTarget = false; icon.preserveAspect = true; icon.gameObject.SetActive(false); }
            for (int i = 0; i < 3; i++)
            {
                chipBox[i] = Pill(detailsPanel, "DetailChip" + i, layout.DetailChips.height);
                chipText[i] = Label(chipBox[i].transform, "Text", "", 12 * k, theme.text, theme.labelFont, TextAlignmentOptions.Center, new Rect(0, 0, 10, layout.DetailChips.height));
                chipText[i].rectTransform.anchorMin = Vector2.zero; chipText[i].rectTransform.anchorMax = Vector2.one;
                chipText[i].rectTransform.offsetMin = new Vector2(6 * k, 0); chipText[i].rectTransform.offsetMax = new Vector2(-6 * k, 0);
            }

            var box = Ui.Rect(detailsPanel, "TextBox");
            Place(box, layout.DetailText);
            box.gameObject.AddComponent<RectMask2D>();
            textContent = Ui.Rect(box, "TextContent");
            textContent.anchorMin = new Vector2(0, 1); textContent.anchorMax = new Vector2(1, 1); textContent.pivot = new Vector2(0.5f, 1);
            detailText = Ui.Text(textContent, "CardText", "", 14 * k, theme.text, theme.bodyFont, TextAlignmentOptions.TopLeft);
            detailText.fontSize = Mathf.Max(14 * k, layout.MinText);
            detailText.textWrappingMode = TextWrappingModes.Normal;
            detailText.rectTransform.anchorMin = new Vector2(0, 1); detailText.rectTransform.anchorMax = new Vector2(1, 1); detailText.rectTransform.pivot = new Vector2(0.5f, 1);
            detailText.rectTransform.anchoredPosition = Vector2.zero;
            detailText.rectTransform.sizeDelta = Vector2.zero;   // (a new rect is 100 x 100: with stretched anchors that adds to the width)
            textScroll = box.gameObject.AddComponent<ScrollRect>();
            textScroll.content = textContent; textScroll.viewport = box; textScroll.horizontal = false; textScroll.movementType = ScrollRect.MovementType.Clamped;

            detailCopies = Label(detailsPanel, "Copies", "", 14 * k, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineLeft, layout.DetailCopies, wrap: true);
            removeButton = Btn(detailsPanel, "RemoveButton", "- Remove", ButtonStyle.Neutral, layout.RemoveButton, () => RemoveSelected(), 16);
            addButton = Btn(detailsPanel, "AddButton", "+ Add", ButtonStyle.Primary, layout.AddButton, () => AddSelected(), 16);
        }

        // One more copy of the selected card. Returns "" or the reason it was refused (which also stands in the panel).
        public string AddSelected()
        {
            if (dialog.Kind != DeckModal.None) return "";
            string reason = model.AddSelected();
            statusNote = "";
            RefreshAll();
            return reason;
        }

        public string RemoveSelected()
        {
            if (dialog.Kind != DeckModal.None || model.SelectedCode == null) return "";
            string reason = model.Remove(model.SelectedCode);
            statusNote = "";
            RefreshAll();
            return reason;
        }

        // The attribute icon (and, for a monster, its type icon) at the right end of the name row, IconSize units each; the name gets the room that is left.
        private void ShowDetailIcons(string attributeName, string typeName)
        {
            var row = layout.DetailName;
            float size = IconSize * k, gap = 6 * k, x = row.xMax;
            var attribute = CardDatabase.GetIcon(attributeName);
            var type = CardDatabase.GetIcon(typeName);
            detailAttribute.gameObject.SetActive(attribute != null);
            detailType.gameObject.SetActive(type != null);
            if (attribute != null) { x -= size; detailAttribute.sprite = attribute; detailAttribute.rectTransform.At(x, row.y + (row.height - size) / 2, size, size); x -= gap; }
            if (type != null) { x -= size; detailType.sprite = type; detailType.rectTransform.At(x, row.y + (row.height - size) / 2, size, size); x -= gap; }
            detailName.rectTransform.sizeDelta = new Vector2(Mathf.Min(row.width, x - row.x), row.height);
        }

        private void RefreshDetails()
        {
            deckGrid.SetSelected(model.SelectedCode);
            var card = model.Selected;
            bool has = card != null;
            detailFace.gameObject.SetActive(has);
            if (!has)
            {
                shownCode = null;
                shine.Hide();
                detailStage.color = Color.clear;
                ShowDetailIcons(null, null);
                detailName.text = "";
                detailCopies.text = "";
                detailText.text = "Pick a card to read it here.";
                foreach (var box in chipBox) box.gameObject.SetActive(false);
                Ui.Restyle(addButton, ButtonStyle.Disabled); Ui.Restyle(removeButton, ButtonStyle.Disabled);
                return;
            }
            detailFace.color = faceColour[(int)card.Frame];
            var light = frameLight[(int)card.Frame];
            detailStage.color = Ui.WithAlpha(light, 0.22f);
            if (card.Code != shownCode)   // an edit of the deck redraws this too: only a different card pops and shines
            {
                shownCode = card.Code;
                shine.Pick(Ui.WithAlpha(light, 0.5f));
            }
            var sprite = PictureOf(card);
            detailThumb.sprite = sprite; detailThumb.enabled = sprite != null;
            detailMark.text = Marks[card.IsMonster ? 0 : card.Frame == CardFrame.Trap ? 2 : 1];
            detailMark.enabled = sprite == null;
            detailName.text = card.Name;
            string attribute = card.IsMonster ? card.Data.stats?.attribute : null, type = card.IsMonster ? card.Data.stats?.monster_type : null;
            ShowDetailIcons(card.IsMonster ? (string.IsNullOrEmpty(attribute) ? null : "Attributes/" + attribute.ToUpperInvariant()) : card.Frame == CardFrame.Trap ? "Attributes/TRAP" : "Attributes/SPELL",
                            string.IsNullOrEmpty(type) ? null : "Types/" + type.Replace(' ', '_'));
            var stats = card.Data.stats ?? new CardStats();
            string kind = card.IsMonster ? (string.IsNullOrEmpty(stats.monster_kind) ? "Monster" : stats.monster_kind + " Monster") : (stats.card_type ?? stats.category);
            ShowChips(kind, card.IsMonster ? "Lv " + card.Level : null, card.IsMonster ? (stats.attribute ?? "").ToUpperInvariant() : null);
            detailText.text = (card.IsMonster ? $"ATK {card.Attack} / DEF {card.Defense}\n" : "") + card.Effect;
            textContent.sizeDelta = new Vector2(0, Mathf.Max(layout.DetailText.height, detailText.GetPreferredValues(detailText.text, layout.DetailText.width, 0).y));
            textContent.anchoredPosition = Vector2.zero;
            int copies = model.CopiesInDeck(card);
            string refusal = model.Edit.CanAdd(card.Code);
            bool copiesFull = refusal == DeckEditModel.CopiesReason;
            detailCopies.text = refusal.Length > 0 && !copiesFull ? refusal : DeckBuilderModel.CopiesText(copies);
            detailCopies.color = refusal.Length > 0 && !copiesFull ? theme.danger : theme.muted;
            Ui.Restyle(addButton, refusal.Length == 0 ? ButtonStyle.Primary : ButtonStyle.Disabled);
            Ui.Restyle(removeButton, copies > 0 ? ButtonStyle.Neutral : ButtonStyle.Disabled);
        }

        // Up to three chips in a row; a chip is as wide as its words.
        private void ShowChips(params string[] texts)
        {
            float x = layout.DetailChips.x, gap = 6 * k;
            for (int i = 0; i < 3; i++)
            {
                bool on = texts[i] != null && texts[i].Length > 0;
                chipBox[i].gameObject.SetActive(on);
                if (!on) continue;
                chipText[i].text = texts[i];
                float w = Mathf.Min(layout.DetailChips.xMax - x, chipText[i].GetPreferredValues(texts[i]).x + 16 * k);
                chipBox[i].rectTransform.At(x, layout.DetailChips.y, w, layout.DetailChips.height);
                x += w + gap;
            }
        }
    }
}
