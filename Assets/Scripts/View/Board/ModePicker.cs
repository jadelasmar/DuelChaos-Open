using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // How a duel starts.
    //   Normal  = a 1v1 duel (a LAN or online game with two chairs; the decks come from the lobby's start message).
    //   Tag     = a 2v2 duel (four chairs).
    //   Test    = the 1v1 test lab: no cards at all, you add and remove any built card yourself, no cover screen (Editor and dev builds).
    //   TagTest = the same test lab on the 2v2 board, with four players.
    public enum DuelMode { Normal, Tag, Test, TagTest }

    // The main menu: the DUEL|CHAOS logo top-left, a column of entries (Play, Deck Builder, Settings, Quit; the dev entries under a small DEV
    // label), the board art on the right that reacts to the selected entry (MenuBoard), a status line at the foot.
    //   Touch:   the first tap SELECTS an entry (orange, its board state, "TAP AGAIN TO OPEN"), a second tap on it opens it, a tap on another entry moves the selection,
    //            a tap on empty space or Back deselects. Dev entries open on the first tap.
    //   Desktop: the pointer hovers an entry (its board state, back to rest on leave) and a click opens it at once; Up / Down select, Enter opens, Escape deselects.
    // Every rect comes from StartScreenLayout (a pure function of the safe area); this class draws them once. Only a change of state animates (one short tween) and
    // nothing runs per frame (a desktop only polls the keyboard, see StartScreenKeys).
    public class ModePicker
    {
        public const string DefaultTagline = "Worlds collide. One table.";
        public const string TapAgain = "TAP AGAIN TO OPEN";

        // What Quit does; a test replaces it.
        public static Action QuitGame = DefaultQuit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSeams() => QuitGame = DefaultQuit;   // domain reload is off: a replaced seam would outlive its test run

        public static void DefaultQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private readonly RectTransform screen;
        private readonly Action<DuelMode> chosen;
        private readonly GameObject root;
        private readonly bool compact;
        private readonly UiTheme theme;
        private readonly IReadOnlyList<StartRow> rows;
        private readonly DeckStore store;
        private readonly StartScreenLayout layout;
        private readonly Ui.CardParts[] cards;
        private readonly Image[] icons;
        private readonly TextMeshProUGUI[] titles, descriptions;
        private int selected = -1, hovered = -1;   // -1 = none: the menu is at rest
        private int burstFor = -1;                 // the entry the last ember burst was for
        private GameObject settingsRoot;
        private TextMeshProUGUI tagline;
        private MenuBoard board;

        public IReadOnlyList<StartRow> Rows => rows;
        public StartScreenLayout Layout => layout;
        public int Selected => selected;
        public int Hovered => hovered;
        public MenuBoard Board => board;
        public bool SettingsOpen => settingsRoot != null;
        public bool MessageShown { get; private set; }

        // chosen: called with the mode when a duel is picked (a dev entry).
        public ModePicker(RectTransform screen, Action<DuelMode> chosen, IReadOnlyList<StartRow> rowSet = null, DeckStore store = null)
        {
            this.screen = screen;
            this.chosen = chosen;
            this.store = store ?? new DeckStore(DeckStore.DefaultFolder);
            StartScreens.Open = StartScreen.ModePicker;
            theme = Ui.Theme;
            compact = HudView.Compact;   // touch: no keyboard keys, no hover
            TouchSlop.Apply();
            var rect = MenuLayout.Screen(screen, "ModePicker");
            root = rect.gameObject;

#if DEVTOOLS || UNITY_EDITOR
            const bool dev = true;
#else
            const bool dev = false;
#endif
            rows = rowSet ?? StartRows.For(dev, StartRows.CanQuit);
            int main = 0;
            foreach (var row in rows) if (!row.Small) main++;
            layout = LayoutFor(rect.rect.size, main, rows.Count - main, UiTheme.MinTextSize);
            int resumed = StartScreens.TakeResumeRow() is string id ? FindRow(id) : -1;
            if (resumed >= 0) selected = burstFor = resumed;   // (a resumed menu is not a new selection: no burst)
            StartScreens.SelectRow(selected >= 0 ? rows[selected].Id : null);

            DrawBoard(rect);
            DrawWordmark(rect);
            string message = NetSession.MenuMessage;   // why the network lobby was left, shown once in place of the tagline
            NetSession.MenuMessage = null;
            bool hasMessage = MessageShown = !string.IsNullOrEmpty(message);
            tagline = Text(rect, "Tagline", hasMessage ? message : DefaultTagline, layout.TaglineSize, hasMessage ? theme.danger : theme.muted, theme.bodyFont, TextAlignmentOptions.Left, layout.Tagline);
            if (layout.Portrait) tagline.alignment = TextAlignmentOptions.Center;
            if (hasMessage) rect.gameObject.AddComponent<StatusLineTimer>().Expired = ClearMessage;

            int n = rows.Count;
            cards = new Ui.CardParts[n]; icons = new Image[n]; titles = new TextMeshProUGUI[n]; descriptions = new TextMeshProUGUI[n];
#if DEVTOOLS || UNITY_EDITOR
            if (layout.DevLabel.width > 0)
            {
                var label = Text(rect, "DevLabel", "DEV", layout.DevLabelSize, theme.muted, theme.labelFont, TextAlignmentOptions.Left, layout.DevLabel);
                label.characterSpacing = 6;
            }
#endif
            for (int i = 0; i < n; i++) DrawEntry(rect, i, layout.Entries[i]);
            ApplyLooks();
            DrawFooter(rect);
            if (!compact) rect.gameObject.AddComponent<StartScreenKeys>().Pressed = Press;   // (a phone has no keyboard)
            // A tap on empty space (the entries and the settings screen take their own taps first) deselects.
            var background = rect.gameObject.AddComponent<Button>();
            background.transition = Selectable.Transition.None;
            background.navigation = new Navigation { mode = Navigation.Mode.None };
            background.onClick.AddListener(Deselect);
            rect.SetAsLastSibling();
        }

        private int FindRow(string id)
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i].Id == id) return i;
            return -1;
        }

        // ---- behaviour ----

        // The red line under the logo (why the last game ended) goes after a few seconds or on the first tap; the tagline comes back.
        public void ClearMessage()
        {
            if (!MessageShown) return;
            MessageShown = false;
            tagline.text = DefaultTagline;
            tagline.color = theme.muted;
        }

        public void Select(int index)
        {
            if (index < 0 || index >= rows.Count || index == selected) return;
            selected = index;
            StartScreens.SelectRow(rows[index].Id);
            ApplyLooks();
        }

        // Back to rest: no entry selected.
        public void Deselect()
        {
            if (SettingsOpen || selected < 0) return;
            selected = -1;
            StartScreens.SelectRow(null);
            ApplyLooks();
        }

        // The pointer is over an entry (-1 = none): a desktop previews its board state while it is there; the selection does not move.
        public void Hover(int index)
        {
            if (index == hovered) return;
            hovered = index;
            ApplyLooks();
        }

        public void Move(int delta)
        {
            hovered = -1;   // the keys take the focus from a pointer that is resting on an entry
            Select(selected < 0 ? (delta > 0 ? 0 : rows.Count - 1) : ((selected + delta) % rows.Count + rows.Count) % rows.Count);
        }

        // A tap or a click on an entry. A desktop opens it at once; a touch screen selects it first and opens it on the second tap (a dev entry opens at once).
        public void RowClicked(int index)
        {
            if (SettingsOpen || index < 0 || index >= rows.Count) return;
            if (compact && !rows[index].Small && selected != index) { Select(index); return; }
            Select(index);
            Start();
        }

        public void Press(StartKey key)
        {
            if (SettingsOpen)
            {
                if (key == StartKey.Back) CloseSettings();
                return;
            }
            switch (key)
            {
                case StartKey.Up: Move(-1); break;
                case StartKey.Down: Move(1); break;
                case StartKey.Confirm: Start(); break;
                case StartKey.Back: Deselect(); break;
            }
        }

        // Opens the selected entry.
        public void Start()
        {
            if (SettingsOpen || selected < 0) return;
            var row = rows[selected];
            switch (StartRows.RouteOf(row))
            {
                case StartRoute.Settings: OpenSettings(); return;
                case StartRoute.Quit: QuitGame(); return;
                case StartRoute.Duel: Ui.Discard(root); chosen(row.Mode.Value); return;
                case StartRoute.Decks: LeaveForPage(); new DeckBuilderView(screen, chosen); return;
                case StartRoute.Replays: LeaveForPage(); new ReplaysView(screen, chosen); return;
                case StartRoute.Play:
                    LeaveForPage();   // the lobby opens on the tab used last (LAN at first)
                    new LanLobbyView(screen, chosen);
                    return;
            }
        }

        // The menu goes and a page takes the screen in the same frame; the board is handed to the canvas to zoom away behind the page (MenuBoard.ZoomAway), under the backdrop
        // the page fades in over. Without the zoom (Reduce effects, Instant, no board) the menu is simply dropped.
        private void LeaveForPage()
        {
            if (board != null && screen.parent != null) board.ZoomAway(screen.parent, screen.GetSiblingIndex());
            Ui.Discard(root);
        }

        public void OpenSettings()
        {
            if (SettingsOpen) return;
            StartScreens.Open = StartScreen.Settings;
            var screenView = new SettingsScreen((RectTransform)root.transform, store.FileCount, CloseSettings);   // a whole screen of its own, over the menu
            settingsRoot = screenView.Root.gameObject;
        }

        public void CloseSettings()
        {
            if (!SettingsOpen) return;
            Ui.Discard(settingsRoot);
            settingsRoot = null;
            StartScreens.Open = StartScreen.ModePicker;
        }

        // ---- drawing ----

        // A selection or a hover: colours, the touch prompt in place of the description, and the board's state (one tween, in MenuBoard). The lit entry (hovered, else
        // selected) has the orange edge and a little orange in its surface.
        private void ApplyLooks()
        {
            int lit = hovered >= 0 ? hovered : selected;
            var glass = theme.GlassFill(compact);   // (the entries are glass: a little see-through on a desktop)
            for (int i = 0; i < rows.Count; i++)
            {
                bool on = i == lit;
                cards[i].Face.color = on ? theme.focus : theme.line;
                var lit14 = Color.Lerp(glass, theme.focus, 0.14f);
                lit14.a = glass.a;
                cards[i].Fill.color = on ? lit14 : glass;
                icons[i].color = on ? theme.focus : theme.text;
                var description = descriptions[i];
                if (description == null) continue;
                bool ask = compact && i == selected;
                string text = ask ? TapAgain : rows[i].Description;
                if (description.text != text) description.text = text;
                description.color = ask ? theme.focus : theme.muted;
            }
            board?.Show(lit >= 0 ? BoardStateOf(rows[lit]) : BoardState.Rest);
            if (lit != burstFor && lit >= 0 && !rows[lit].Small) board?.Burst(layout.Entries[lit]);   // one burst each time another entry lights
            burstFor = lit;
        }

        public static BoardState BoardStateOf(StartRow row)
        {
            switch (row.Id)
            {
                case StartRows.Play: return BoardState.Play;
                case StartRows.Decks: return BoardState.Decks;
                case StartRows.Settings: return BoardState.Settings;
                case StartRows.Quit: return BoardState.Quit;
            }
            return BoardState.Rest;
        }

        // The layout for the safe area; the wordmark is measured in the display font with a throw-away text.
        private static StartScreenLayout LayoutFor(Vector2 area, int main, int dev, float minText)
        {
            var probeObject = new GameObject("Measure", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var probe = probeObject.AddComponent<TextMeshProUGUI>();
                probe.font = Ui.Theme.displayFont;
                probe.textWrappingMode = TextWrappingModes.NoWrap;
                return StartScreenLayout.Make(area.x, area.y, main, dev, (word, fontSize) => { probe.fontSize = fontSize; return probe.GetPreferredValues(word).x; }, minText);
            }
            finally { UnityEngine.Object.DestroyImmediate(probeObject); }
        }

        // The board art, behind everything, in the room right of the entries: teal far row, orange near row.
        private void DrawBoard(RectTransform parent)
        {
            if (layout.Table.width <= 0) return;   // no room beside the entries (a portrait screen)
            var t = LayoutTuning.Current.mainMenu;
            board = new MenuBoard(parent, layout.Table, Mathf.Max(2, Mathf.Round(t.boardLine * layout.K)), t, layout.K, theme.foe, theme.you, theme.muted, theme.focus, MenuSprites.Icon(MenuIcon.Settings));
        }

        private void DrawWordmark(RectTransform parent)
        {
            float size = layout.WordmarkSize;
            Wordmark(parent, "Duel", StartScreenLayout.FirstWord, size, theme.you, layout.First);
            Wordmark(parent, "Chaos", StartScreenLayout.SecondWord, size, theme.foe, layout.Second);
            DrawMark(parent, layout.Mark, size);
        }

        // The mark between the words: an orange bar and a teal bar crossing over a thin jagged rift line. The bars cross each other on the
        // line, so the two colours meet only there. Plain rotated rectangles and the tile sprite: nothing is drawn again after this.
        private void DrawMark(RectTransform parent, Rect at, float size)
        {
            var mark = Ui.Rect(parent, "Mark");
            Place(mark, at);
            RiftLine(mark, at.height);
            float length = at.width * 1.15f, thick = Mathf.Max(4, Mathf.Round(size * 0.1f));
            Bar(mark, "BarOrange", theme.you, length, thick, 40);
            Bar(mark, "BarTeal", theme.foe, length, thick, -40);
        }

        // The logo's rift line: the tile turned upright (orange on its left, teal on its right), centred on the mark. The one use of the tile.
        private static void RiftLine(RectTransform mark, float height)
        {
            var line = Ui.Image(mark, "RiftLine", Color.white, UiSprites.RiftLineTile());
            line.type = Image.Type.Tiled;
            line.raycastTarget = false;
            var rt = line.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(height, UiSprites.RiftLineHeight);
            rt.localEulerAngles = new Vector3(0, 0, 90);
        }

        private static void Bar(RectTransform parent, string name, Color colour, float length, float thickness, float degrees)
        {
            var bar = Ui.Image(parent, name, colour);
            bar.raycastTarget = false;
            var rt = bar.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(length, thickness);
            rt.localEulerAngles = new Vector3(0, 0, degrees);
        }

        private void Wordmark(RectTransform parent, string name, string word, float size, Color colour, Rect at)
        {
            var text = Ui.Text(parent, name, word, size, colour, theme.displayFont, TextAlignmentOptions.Left);
            text.fontSize = size;   // Ui.Text snaps to the type scale; the wordmark is its documented exception (UiTheme.WordmarkSize)
            text.textWrappingMode = TextWrappingModes.NoWrap;
            Place(text.rectTransform, at);
        }

        // A text of the menu: sized in dp of the layout (the menu's own scale), so Ui.Text's snapping is undone.
        private static TextMeshProUGUI Text(RectTransform parent, string name, string text, float fontSize, Color colour, TMP_FontAsset font, TextAlignmentOptions align, Rect at)
        {
            var tmp = Ui.Text(parent, name, text, fontSize, colour, font, align);
            tmp.fontSize = fontSize;
            Place(tmp.rectTransform, at);
            return tmp;
        }

        private static void Place(RectTransform rt, Rect at) => rt.At(at.x, at.y, at.width, at.height);

        // One entry: a card (chamfered, its depth drawn once), an icon, the title and the description. All of it is static pictures and text: selecting only
        // changes colours.
        private void DrawEntry(RectTransform parent, int index, Rect at)
        {
            var row = rows[index];
            float k = layout.K, h = at.height, depth = Mathf.Max(3, Mathf.Round(4 * k)), cut = Mathf.Min(layout.Cut, h / 3);
            var card = Ui.Card(parent, "Entry_" + row.Id, "Row_" + row.Id, cut, depth);
            cards[index] = card;
            Place(card.Root, at);
            var plate = card.Face;
            var button = plate.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = plate;
            button.onClick.AddListener(() => RowClicked(index));
            var info = plate.gameObject.AddComponent<ButtonInfo>();
            var pointer = plate.gameObject.AddComponent<Clickable>();   // the click sound (and, on a desktop, the hover)
            pointer.Clicked = () => { if (info.ClickSound != null) AudioLibrary.Play(info.ClickSound); };
            if (!compact)   // a touch screen has no hover (and its long press would light an entry)
            {
                pointer.HoverStart = () => Hover(index);
                pointer.HoverEnd = () => { if (hovered == index) Hover(-1); };
            }

            float pad = Mathf.Round(cut * 0.6f + 16 * k);
            float iconSize = row.Small ? Mathf.Round(22 * k) : Mathf.Min(Mathf.Round(36 * k), h * 0.6f);
            var icon = Ui.Image(plate.rectTransform, "Icon", theme.text, MenuSprites.Icon(row.Icon));
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            icon.rectTransform.At(pad, (h - iconSize) / 2, iconSize, iconSize);
            icons[index] = icon;

            float textX = pad + iconSize + 14 * k, tagW = row.Tag == null ? 0 : Mathf.Ceil(70 * k);
            float textW = Mathf.Max(0, at.width - textX - pad - tagW);
            if (row.Small)
            {
                var title = Ui.Text(plate.rectTransform, "Title", row.Title, layout.DevTitleSize, theme.text, HeadingFor(layout.DevTitleSize), TextAlignmentOptions.MidlineLeft);
                title.fontSize = layout.DevTitleSize;
                title.font = HeadingFor(layout.DevTitleSize);
                title.textWrappingMode = TextWrappingModes.NoWrap;
                title.enableAutoSizing = true;   // (CARD LAB 2V2 on a narrow portrait screen)
                title.fontSizeMin = Mathf.Min(UiTheme.MinTextSize, layout.DevTitleSize);
                title.fontSizeMax = layout.DevTitleSize;
                title.rectTransform.At(textX, 0, textW, h);
                titles[index] = title;
                return;
            }

            float titleH = Mathf.Ceil(layout.TitleSize * 1.1f), descLine = Mathf.Ceil(layout.DescriptionSize * 1.25f);
            int lines = layout.DescriptionLines;
            float descH = Mathf.Min(lines * descLine, h - titleH - 6 * k), block = titleH + 2 * k + descH, top = Mathf.Max(0, (h - block) / 2);
            var titleText = Ui.Text(plate.rectTransform, "Title", row.Title, layout.TitleSize, theme.text, HeadingFor(layout.TitleSize), TextAlignmentOptions.BottomLeft);
            titleText.fontSize = layout.TitleSize;
            titleText.font = HeadingFor(layout.TitleSize);
            titleText.textWrappingMode = TextWrappingModes.NoWrap;
            titleText.enableAutoSizing = true;   // a long title on a narrow portrait screen (CARD LAB 2V2) shrinks instead of running out of its card
            titleText.fontSizeMin = Mathf.Min(UiTheme.MinTextSize, layout.TitleSize);
            titleText.fontSizeMax = layout.TitleSize;
            titleText.rectTransform.At(textX, top, textW, titleH);
            titles[index] = titleText;
            var description = Ui.Text(plate.rectTransform, "Description", row.Description, layout.DescriptionSize, theme.muted, theme.bodyFont, TextAlignmentOptions.TopLeft);
            description.fontSize = layout.DescriptionSize;
            description.overflowMode = TextOverflowModes.Ellipsis;
            description.rectTransform.At(textX, top + titleH + 2 * k, textW, descH);
            descriptions[index] = description;
            if (row.Tag == null) return;
            // muted, not teal: the selected entry is orange, and the two colours meet only on the logo
            var tag = Ui.Text(plate.rectTransform, "Tag", row.Tag, layout.TagSize, theme.muted, theme.labelFont, TextAlignmentOptions.MidlineRight);
            tag.fontSize = layout.TagSize;
            tag.textWrappingMode = TextWrappingModes.NoWrap;
            tag.rectTransform.At(at.width - pad - tagW, 0, tagW, h);
        }

        // The condensed heading font closes up below 22 units (UiTheme.MinBigShouldersSize): a smaller title uses Barlow Bold.
        private TMP_FontAsset HeadingFor(float size) => size >= UiTheme.MinBigShouldersSize ? theme.headingFont : theme.bodyBold;

        // The status line at the foot: a solid strip, the text from what is known on this device.
        private void DrawFooter(RectTransform parent)
        {
            var strip = Ui.Image(parent, "Footer", theme.panel);
            strip.raycastTarget = false;
            Place(strip.rectTransform, layout.Footer);
#if DEVTOOLS || UNITY_EDITOR
            const bool dev = true;
#else
            const bool dev = false;
#endif
            string text = MenuFooter.Text(store.FileCount,RelaySettings.Key != "", RelaySettings.Url, GameInfo.Version, dev);
            var line = Text(parent, "FooterText", text, layout.FooterSize, theme.muted, theme.bodyFont, layout.Portrait ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft, layout.FooterText);
            line.textWrappingMode = layout.Portrait ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            line.overflowMode = TextOverflowModes.Ellipsis;
        }
    }
}
