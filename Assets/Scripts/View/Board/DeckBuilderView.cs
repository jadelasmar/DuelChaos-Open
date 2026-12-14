using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The deck builder, deck first: a top bar (menu, deck drop-down, counts, undo / copy / paste / delete, saved) and two
    // panels: your DECK as one grid of cards (its facts, one filter bar, each group of the deck with a minus on each card, then that group's vault, the spare copies
    // the player owns, with a plus on each) and the selected card with Remove and Add. Every change is saved at once by the DeckEditModel; this class only draws
    // the DeckBuilderModel and sends it the player's taps and keys. The rects come from DeckBuilderLayout (a pure function of the safe area).
    // Only the cells in view exist (CardGridView): a fixed set is reused as the grid scrolls, and nothing is made while idle or scrolling.
    // This file: the screen, the top bar and the input. .Deck.cs: the deck panel. .Filters.cs: the filter bar. .Selection.cs: the selection. .Details.cs: the preview.
    public sealed partial class DeckBuilderView
    {
        private const int MaxSearchChars = 40, MaxMessageChars = 220, MaxNoticeChars = 110;

        private readonly RectTransform screen, root;
        private readonly Action<DuelMode> chosen;
        private readonly DeckStore store;
        private readonly Func<PoolCard, Sprite> picture;   // the 200 x 290 scan (grids, details)
        private readonly Func<PoolCard, Sprite> pictureArgument;
        private readonly DeckBuilderModel model;
        private readonly DeckBuilderLayout layout;
        private readonly UiTheme theme;
        private readonly MenuLayout size;
        private readonly DeckDialog dialog;
        private readonly DropdownList dropdown;
        private readonly float k;
        private readonly Color[] faceColour = new Color[Enum.GetValues(typeof(CardFrame)).Length];
        private readonly Color[] frameLight = new Color[Enum.GetValues(typeof(CardFrame)).Length];   // each frame's c1: the colour of the stage light and the glow

        // The clipboard; a test swaps them.
        public Func<string> ReadClipboard = () => GUIUtility.systemCopyBuffer;
        public Action<string> WriteClipboard = text => GUIUtility.systemCopyBuffer = text;

        private Button deckButton, undoButton, copyButton, pasteButton, deleteButton;
        private TextMeshProUGUI deckName, mainText, extraText, legalText, savedText, titleText, noticeText;
        private Image legalBox, legalCheck;
        private string statusNote = "";   // "Copied" or "Imported" until the next change

        public DeckBuilderModel Model => model;
        public DeckBuilderLayout Layout => layout;
        internal UiTheme Theme => theme;
        internal Color FaceColour(CardFrame frame) => faceColour[(int)frame];
        public DeckModal Modal => dialog.Kind;
        public string ModalText => dialog.BodyText;
        public bool DropdownOpen => dropdown.IsOpen;
        public string SavedText => savedText.text;
        public PoolFocus Focus { get; private set; }

        // store / picture: for a test; the game uses the player's decks (the server mirror) and the CardLibrary.
        public DeckBuilderView(RectTransform screen, Action<DuelMode> chosen, string deckId = null, DeckStore store = null, Func<PoolCard, Sprite> picture = null)
        {
            OpenTiming.Begin("DeckBuilder");
            this.screen = screen;
            this.chosen = chosen;
            this.store = store ?? new DeckStore(DeckStore.DefaultFolder);
            pictureArgument = picture;
            this.picture = picture ?? (card => CardPictures.Full(card.Data));
            theme = Ui.Theme;
            size = MenuLayout.Current;
            model = new DeckBuilderModel(this.store, deckId ?? StartScreens.PoolDeckId);
            StartScreens.Open = StartScreen.DeckBuilder;
            StartScreens.PoolDeckId = model.Deck.id;
            foreach (CardFrame frame in Enum.GetValues(typeof(CardFrame)))
            {
                faceColour[(int)frame] = theme.Layout.Get(frame).C2;
                frameLight[(int)frame] = theme.Layout.Get(frame).C1;
            }

            root = MenuLayout.Screen(screen, "DeckBuilder");
            OpenTiming.Mark("model");
            foreach (string line in model.Decks.Notices) if (!StartScreens.DeckNotices.Contains(line)) StartScreens.DeckNotices.Add(line);
            bool notice = StartScreens.DeckNotices.Count > 0;
            layout = DeckBuilderLayout.Make(root.rect.width, root.rect.height, notice);
            k = layout.K;
            dialog = new DeckDialog(root, size, theme, size.Padding);
            dropdown = new DropdownList(root, theme);
            levelPicker = new LevelPicker(root);
            BuildTop();
            BuildNotice();
            OpenTiming.Mark("top");
            BuildDeck();
            BuildFilters();
            OpenTiming.Mark("cells");
            BuildDetails();
            OpenTiming.Mark("details");
            var firstCard = model.Entries.FirstOrDefault(e => !e.IsHeader).Code ?? (model.Pool.Results.Count > 0 ? model.Pool.Results[0].Code : null);
            model.Select(firstCard);
            RefreshAll();
            OpenTiming.Mark("refresh");
            Ui.DisableNavigation(root);
            var keys = root.gameObject.AddComponent<PoolKeysReader>();
            keys.Pressed = Press;
            keys.Typing = () => search.isFocused;
            root.SetAsLastSibling();   // above the debug buttons too
            OpenTiming.Done();
        }

        // ---- small builders ----

        private static void Place(RectTransform rt, Rect r) => rt.At(r.x, r.y, r.width, r.height);

        internal TextMeshProUGUI Label(Transform parent, string name, string text, float fontSize, Color colour, TMP_FontAsset font, TextAlignmentOptions align, Rect at, bool wrap = false)
        {
            fontSize = Mathf.Max(fontSize, layout.MinText);   // (never under the least the screen's text may be: 18)
            var tmp = Ui.Text(parent, name, text, fontSize, colour, font, align);
            tmp.fontSize = fontSize;
            if (theme.IsBigShoulders(font)) tmp.font = theme.HeadingFor(fontSize) == theme.headingFont ? font : theme.bodyBold;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            Place(tmp.rectTransform, at);
            return tmp;
        }

        private Button Btn(Transform parent, string name, string label, ButtonStyle style, Rect at, UnityAction onClick, float fontSize = 14)
        {
            var button = Ui.Button(parent, name, label, style, onClick, Mathf.Max(fontSize * k, layout.MinText));
            Place((RectTransform)button.transform, at);
            button.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode = TextWrappingModes.NoWrap;
            return button;
        }

        // A pill (the "x2" badge, a chip, the count of a header): raised fill, a line-coloured ring, ends as round as the height allows. The caller places it.
        internal Image Pill(Transform parent, string name, float height)
        {
            var pill = Ui.Image(parent, name, theme.raised, UiSprites.Pill(height));
            pill.type = Image.Type.Sliced; pill.raycastTarget = false;
            var ring = Ui.Image(pill.transform, "DecorRing", theme.line, UiSprites.PillRing(height));
            ring.type = Image.Type.Sliced; ring.raycastTarget = false;
            ring.rectTransform.Fill();
            return pill;
        }

        // A picture left of a button's label (a ghost icon button): it wears the label's colour in every state, and the label gives up the room it takes.
        // A sprite that is not there yet (an icon missing until Build Duel UI finds it) leaves the button as a plain label.
        private void AddIcon(Button button, Sprite sprite)
        {
            if (sprite == null) return;
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            var icon = Ui.Image(button.transform, "Icon", label.color, sprite);
            icon.raycastTarget = false; icon.preserveAspect = true;
            float size = 20 * k, edge = 10 * k;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0, 0.5f);
            icon.rectTransform.pivot = new Vector2(0, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(edge, 0);
            icon.rectTransform.sizeDelta = new Vector2(size, size);
            label.rectTransform.offsetMin = new Vector2(edge + size + 2 * k, label.rectTransform.offsetMin.y);
            button.GetComponent<ButtonFx>().SetIcon(icon);
        }

        private static void AsPill(Image outer) => Ui.AsPill(outer);

        // A filter chip or drop-down of the filter bar: a pill 40 units high drawn inside its (taller) rect, and the rest of the rect, up to the full height,
        // still takes the tap (raycastPadding), so the look is slim and the target is 48.
        private Button ChipBtn(Transform parent, string name, string label, ButtonStyle style, Rect at, UnityAction onClick, float fontSize)
        {
            var button = Btn(parent, name, label, style, at, onClick, fontSize);
            var rt = (RectTransform)button.transform;
            var outer = rt.GetComponent<Image>();
            float inset = Mathf.Max(0, (at.height - 40) / 2);
            if (inset > 0)
            {
                Place(rt, new Rect(at.x, at.y + inset, at.width, at.height - 2 * inset));
                outer.raycastPadding = new Vector4(0, -inset, 0, -inset);
            }
            AsPill(outer);
            return button;
        }

        private RectTransform Panel(string name, Rect at)
        {
            var panel = Ui.Panel(root, name, PanelKind.Solid).rectTransform;
            Place(panel, at);
            return panel;
        }

        // ---- the top bar ----

        private void BuildTop()
        {
            // One glass bar behind the whole top row (e1: a rim and a soft shadow), a little wider than the controls so the ghost buttons do not touch its ends.
            var bar = layout.TopBar;
            float barPad = 8 * k;
            Elevation.E1(root, "DecorTopBar", new Rect(Mathf.Max(0, bar.x - barPad), bar.y - 4 * k, Mathf.Min(root.rect.width, bar.width + 2 * barPad), bar.height + 8 * k), theme.GlassFill(HudView.Compact));
            var back = Btn(root, "MenuButton", "Back", ButtonStyle.Ghost, layout.MenuButton, Back).AsCancel();
            AddIcon(back, theme.iconBack);
            titleText = Label(root, "Title", "DECK BUILDER", 24 * k, theme.text, theme.headingFont, TextAlignmentOptions.MidlineLeft, layout.Title);
            titleText.enableAutoSizing = true; titleText.fontSizeMin = 14 * k; titleText.fontSizeMax = 24 * k;
            deckButton = Btn(root, "DeckDropdown", "", ButtonStyle.Neutral, layout.DeckDropdown, OpenDeckMenu);
            deckName = deckButton.GetComponentInChildren<TextMeshProUGUI>();
            deckName.rectTransform.offsetMin = new Vector2(10 * k, 0); deckName.rectTransform.offsetMax = new Vector2(-34 * k, 0);
            deckName.alignment = TextAlignmentOptions.MidlineLeft;
            deckName.overflowMode = TextOverflowModes.Ellipsis;
            var chevron = Ui.Image(deckButton.transform, "Chevron", theme.muted, theme.iconChevron);
            chevron.raycastTarget = false;
            chevron.rectTransform.anchorMin = chevron.rectTransform.anchorMax = new Vector2(1, 0.5f);
            chevron.rectTransform.pivot = new Vector2(1, 0.5f);
            chevron.rectTransform.anchoredPosition = new Vector2(-8 * k, 0);
            chevron.rectTransform.sizeDelta = new Vector2(22 * k, 22 * k);

            mainText = Chip("MainChip", layout.MainChip, out var mainBox);
            AsPill(mainBox);
            BuildProgress(mainBox);
            extraText = Chip("ExtraChip", layout.ExtraChip, out var extraBox);
            legalText = Chip("LegalChip", layout.LegalChip, out legalBox);
            legalText.rectTransform.offsetMin = new Vector2(24 * k, 0);
            legalCheck = Ui.Image(legalBox.transform, "Check", theme.text, theme.iconCheck);
            legalCheck.raycastTarget = false;
            legalCheck.rectTransform.anchorMin = legalCheck.rectTransform.anchorMax = new Vector2(0, 0.5f);
            legalCheck.rectTransform.pivot = new Vector2(0, 0.5f);
            legalCheck.rectTransform.anchoredPosition = new Vector2(8 * k, 0);
            legalCheck.rectTransform.sizeDelta = new Vector2(18 * k, 18 * k);

            undoButton = Btn(root, "UndoButton", "Undo", ButtonStyle.Ghost, layout.Undo, () => Run(model.Undo()));
            copyButton = Btn(root, "CopyButton", "Copy", ButtonStyle.Ghost, layout.Copy, CopyCode);
            pasteButton = Btn(root, "PasteButton", "Paste", ButtonStyle.Ghost, layout.Paste, PasteCode);
            deleteButton = Btn(root, "DeleteButton", "Delete", ButtonStyle.Danger, layout.Delete, AskDelete);
            AddIcon(undoButton, theme.iconUndo); AddIcon(copyButton, theme.iconCopy); AddIcon(pasteButton, theme.iconPaste); AddIcon(deleteButton, theme.iconTrash);
            savedText = Label(root, "Saved", "", 14 * k, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineRight, layout.Saved);
            savedText.textWrappingMode = TextWrappingModes.NoWrap;
            foreach (var hidden in new GameObject[] { titleText.gameObject, extraBox.gameObject, legalBox.gameObject }) hidden.SetActive(false);   // (the top bar has no room for them)
        }

        // One line under the top bar naming what the deck store could not load (and what it moved aside), with a button that dismisses it for good.
        private void BuildNotice()
        {
            var notices = StartScreens.DeckNotices;
            if (notices.Count == 0) return;
            noticeText = Chip("Notice", layout.Notice, out _);
            noticeText.name = "NoticeText";
            noticeText.alignment = TextAlignmentOptions.MidlineLeft;
            noticeText.color = theme.danger;
            noticeText.rectTransform.offsetMin = new Vector2(12 * k, 0);
            noticeText.text = Shorten(notices[0], MaxNoticeChars) + (notices.Count > 1 ? $"  (and {notices.Count - 1} more)" : "");
            Place((RectTransform)Ui.CloseButton(root, "NoticeClose", DismissNotice).transform, layout.NoticeClose);
        }

        public string NoticeText => noticeText != null ? noticeText.text : null;

        // The notice is gone for good (the builder is made again without its line, so the panels use the room).
        public void DismissNotice()
        {
            if (noticeText == null || dialog.Kind != DeckModal.None) return;
            StartScreens.DeckNotices.Clear();
            Ui.Discard(root.gameObject);
            new DeckBuilderView(screen, chosen, model.Deck.id, store, pictureArgument);
        }

        // The progress of the card count: a pill-shaped fill clipped to a share of the chip's width by a mask (changing the mask's anchor is all a refresh does).
        private RectTransform progress;
        private Image progressFill;

        private void BuildProgress(Image box)
        {
            var inside = box.transform.Find("Fill");
            progress = Ui.Rect(inside, "DecorProgress");
            progress.Fill();
            progress.gameObject.AddComponent<RectMask2D>();
            var size = box.rectTransform.rect.size - new Vector2(2, 2);
            progressFill = Ui.Image(progress, "DecorProgressFill", Color.clear, UiSprites.Pill(size.y));
            progressFill.type = Image.Type.Sliced; progressFill.raycastTarget = false;
            var rt = progressFill.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0.5f); rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = size;
        }

        private TextMeshProUGUI Chip(string name, Rect at, out Image box)
        {
            box = Ui.Panel(root, name, PanelKind.Chip);
            Place(box.rectTransform, at);
            box.raycastTarget = false;
            var text = Label(box.transform, "Text", "", 14 * k, theme.text, theme.labelFont, TextAlignmentOptions.Center, new Rect(0, 0, at.width, at.height));
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(4 * k, 0); text.rectTransform.offsetMax = new Vector2(-4 * k, 0);
            return text;
        }

        private void RefreshTop()
        {
            var deck = model.Deck;
            deckName.text = deck.name;
            int main = model.Edit.MainCount, extra = model.Edit.ExtraCount;
            mainText.text = $"{main}/{DeckValidator.MaxMain}";
            mainText.color = main >= DeckValidator.MinMain && main <= DeckValidator.MaxMain && model.Legal ? theme.text : theme.danger;
            extraText.text = $"Extra {extra} / {DeckValidator.MaxExtra}";
            extraText.color = extra <= DeckValidator.MaxExtra ? theme.text : theme.danger;
            bool legal = model.Legal;
            legalText.text = legal ? "Legal" : "Not legal";
            legalText.color = legal ? theme.text : theme.danger;
            legalCheck.gameObject.SetActive(legal);
            legalBox.color = legal ? theme.muted : Ui.WithAlpha(theme.danger, 0.9f);
            legalText.rectTransform.offsetMin = new Vector2((legal ? 26 : 4) * k, 0);
            Ui.Restyle(undoButton, model.Edit.CanUndo ? ButtonStyle.Ghost : ButtonStyle.GhostOff);
            Ui.Restyle(deleteButton, ButtonStyle.Danger);
            // The count pill fills as the deck grows towards its 60 cards; its colour says where it stands: short of 40, in range, over.
            float share = Mathf.Clamp01(main / (float)DeckValidator.MaxMain);
            progress.anchorMax = new Vector2(share, 1);
            progressFill.color = Ui.WithAlpha(main < DeckValidator.MinMain ? theme.muted : main > DeckValidator.MaxMain ? theme.danger : theme.focus, 0.3f);
            savedText.text = statusNote.Length > 0 ? statusNote : model.SaveStatus;
            savedText.color = model.Edit.SaveError.Length > 0 ? theme.danger : theme.muted;
        }

        // ---- actions of the top bar ----

        // Runs a model call and redraws; a refusal is said in a message.
        private void Run(string reason)
        {
            statusNote = "";
            if (reason.Length > 0) Message(reason);
            RefreshAll();
        }

        private void Message(string text)
        {
            if (dialog.Kind != DeckModal.None) return;
            dialog.Open(DeckModal.Message, "Cannot do that", Shorten(text), "OK", ButtonStyle.Primary, 3, dialog.Close, cancelButton: false);
        }

        private static string Shorten(string text, int max = MaxMessageChars) => text.Length > max ? text.Substring(0, max - 3) + "..." : text;

        public void OpenDeckMenu()
        {
            if (dialog.Kind != DeckModal.None) return;
            if (dropdown.IsOpen) { dropdown.Close(); return; }
            var decks = model.Decks.Decks;
            var texts = new List<string>();
            foreach (var deck in decks)
            {
                string tag = DeckListModel.Tag(deck);
                texts.Add(tag == "READY" ? deck.name : $"{deck.name}   ·   {tag}");
            }
            int actionsFrom = texts.Count;
            texts.Add("+ New deck");
            texts.Add("Duplicate this deck");
            texts.Add("Rename this deck");
            var anchor = layout.DeckDropdown;
            dropdown.Open(anchor, texts, model.Decks.Selected, index =>
            {
                if (index < actionsFrom) { model.SwitchDeck(decks[index].id); statusNote = ""; StartScreens.PoolDeckId = model.Deck.id; RefreshAll(); }
                else if (index == actionsFrom) Run(model.NewDeck());
                else if (index == actionsFrom + 1) Run(model.DuplicateDeck());
                else BeginRename();
            }, Mathf.Max(layout.ListFont * k, layout.MinText), 48 * k, actionsFrom, 300 * k);
        }

        public void BeginRename()
        {
            if (dialog.Kind != DeckModal.None) return;
            dialog.Open(DeckModal.Rename, "Rename deck", $"Names have 1 to {DeckStore.MaxNameLength} letters.", "SAVE", ButtonStyle.Primary, 1, CommitRename, model.Deck.name);
        }

        private void CommitRename()
        {
            if (dialog.Kind != DeckModal.Rename) return;
            string error = model.RenameDeck(dialog.FieldText);
            if (error.Length > 0) { dialog.SetBody(Shorten(error)); return; }
            dialog.Close();
            RefreshAll();
        }

        public void CopyCode()
        {
            if (dialog.Kind != DeckModal.None) return;
            WriteClipboard(model.Export());
            statusNote = "Copied";
            RefreshTop();
        }

        public void PasteCode()
        {
            if (dialog.Kind != DeckModal.None) return;
            string text;
            try { text = ReadClipboard(); }
            catch (Exception) { Message("The clipboard could not be read."); return; }
            string error = model.Import(text ?? "");
            if (error.Length > 0) { Message(error); return; }
            statusNote = "Imported";
            StartScreens.PoolDeckId = model.Deck.id;
            RefreshAll();
        }

        public void AskDelete()
        {
            if (dialog.Kind != DeckModal.None) return;
            dialog.Open(DeckModal.DeleteConfirm, "Delete deck?", $"\"{model.Deck.name}\" will be deleted for good. This cannot be undone.", "DELETE", ButtonStyle.Danger, 3, ConfirmDelete);
        }

        private void ConfirmDelete()
        {
            dialog.Close();
            string error = model.DeleteDeck();
            StartScreens.PoolDeckId = model.Deck.id;
            Run(error);
        }

        // The Back button (and Escape): back to the main menu on the DECK BUILDER entry.
        public void Back()
        {
            if (dialog.Kind != DeckModal.None) return;
            Ui.Discard(root.gameObject);
            StartScreens.KeepSelectedRow();
            new ModePicker(screen, chosen);
        }

        // ---- input ----

        public void Press(PoolKey key)
        {
            if (dialog.Kind != DeckModal.None)
            {
                if (key == PoolKey.Back) dialog.Close();
                else if (key == PoolKey.Confirm && dialog.Kind == DeckModal.Rename) CommitRename();
                else if (key == PoolKey.Confirm && dialog.Kind == DeckModal.Message) dialog.Close();   // (Enter never confirms a delete or a clear)
                return;
            }
            if (dropdown.IsOpen) { if (key == PoolKey.Back) dropdown.Close(); return; }
            if (levelPicker.IsOpen) { if (key == PoolKey.Back) levelPicker.Close(); return; }
            if (Focus == PoolFocus.Search)
            {
                if (key == PoolKey.Back || key == PoolKey.Down || key == PoolKey.Confirm || key == PoolKey.Tab) SetFocus(PoolFocus.List);
                return;
            }
            switch (key)
            {
                case PoolKey.Back: Back(); return;
                case PoolKey.FocusSearch: SetFocus(PoolFocus.Search); return;
                case PoolKey.Undo: Run(model.Undo()); return;
                case PoolKey.Confirm:
                case PoolKey.Plus: AddSelected(); return;
                case PoolKey.Minus:
                case PoolKey.Delete: RemoveSelected(); return;
                default: MoveSelection(key); return;
            }
        }

        private void SetFocus(PoolFocus focus)
        {
            if (Application.isPlaying)
            {
                if (focus == PoolFocus.Search) search.ActivateInputField();
                else if (Focus == PoolFocus.Search) search.DeactivateInputField();
            }
            Focus = focus;
        }

        // The deck or the pool changed: the numbers, the visible grid (its place kept), the filter bar and the preview.
        private void RefreshAll()
        {
            RefreshTop();
            RefreshDeck();
            RefreshFilters();
            RefreshGrid(false);
            RefreshDetails();
        }
    }
}
