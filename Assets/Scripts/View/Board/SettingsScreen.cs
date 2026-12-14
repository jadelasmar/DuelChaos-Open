using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The main menu's Settings: a full screen (not a panel) with a back button, a title, a rail of six categories on the left (Sound, Display, Performance,
    // Gameplay, Online, About) and the rows of the chosen category on the right (Jad, 2026-11-16: no long scroll). A category that does not fit scrolls with the
    // right scrollbar. It holds no duel object. Every row is a Neutral button (a switch or a cycle, its value on the right) or a slider; a switch
    // that is on shows its value in the selection colour. One design for phone and desktop: the rows stretch from the rail to the same margin on the right as the rail
    // has on the left (Jad's phone test, 2026-11-17: a wide phone left a third of the screen empty), 56 high (above the 48 tap minimum), 8 apart; the text is 22.
    // Everything saved lives in GameSettings and the classes it names; this class only draws them and sends them the taps. Nothing animates or runs per frame.
    // The in-duel gear menu is the separate, smaller SettingsPanel.
    public sealed class SettingsScreen
    {
        public readonly RectTransform Root;
        public Action Back;

        private readonly LayoutTuning.SettingsGroup t;   // copied once when the screen is built; nothing here reads the asset later
        public static readonly string[] Categories = { "Sound", "Display", "Performance", "Gameplay", "Online", "About" };
        private static int remembered;   // the category that was open: a screen that is built again (a new shape) opens on it

        private RectTransform content;   // the page of the category being built
        private RectTransform viewport;
        private readonly List<RectTransform> pages = new List<RectTransform>();
        private readonly List<Button> railButtons = new List<Button>();
        private readonly ScrollRect scroll;
        private Scrollbar scrollbar;
        private readonly MenuLayout size;
        private readonly UiTheme theme;
        private readonly DeckDialog dialog;
        private readonly bool compact;
        private readonly float rowH, labelSize;
        private float width;   // of a row: what is left right of the rail, in the units of a page (the page is drawn `scale` times larger)
        private float scale = 1;
        private readonly List<Action> refreshers = new List<Action>();
        private readonly string relayHost;
        private float y;
        private TextMeshProUGUI saverNote;

        public DeckModal Modal => dialog.Kind;
        public bool Compact => compact;
        public string SaverNote => saverNote.text;

        // parent: the rect the screen fills (the safe area). decks: how many decks there are, for the About block.
        public SettingsScreen(RectTransform parent, int decks, Action back)
        {
            Back = back;
            theme = Ui.Theme;
            size = MenuLayout.Current;
            compact = HudView.Compact;   // touch: the keep-awake row instead of the window row
            t = LayoutTuning.Current.settings;
            rowH = t.rowHeight;
            labelSize = t.labelSize;
            Root = MenuLayout.Screen(parent, "SettingsScreen");
            float pad = size.Padding, top = t.topBar, backW = t.backWidth;
            TouchSlop.Apply();
            dialog = new DeckDialog(Root, size, theme, pad);

            var back1 = Ui.Button(Root, "SettingsBack", "Back", ButtonStyle.Neutral, () => Close(), size.ButtonLabel).AsCancel();
            ((RectTransform)back1.transform).At(pad, pad, backW, top);
            var title = Ui.Text(Root, "Title", "SETTINGS", size.Heading, theme.text, theme.headingFont, TextAlignmentOptions.MidlineLeft);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.rectTransform.At(pad + backW + pad, pad, Root.rect.width - backW - 3 * pad, top);

            // The rows live in one e1 panel behind the viewport; PlaceViewport sizes both (the panel is capped in width and, with the rail, centred in the free room).
            this.pad = pad;
            contentPanel = Ui.Box(Root, "DecorContentPanel", theme.panel, theme.line, PanelKind.Solid).rectTransform;
            contentPanel.anchorMin = Vector2.zero; contentPanel.anchorMax = Vector2.one;
            viewport = Ui.Rect(Root, "Scroll");
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0, pad);
            viewport.offsetMax = new Vector2(0, -(pad + top + size.Gap));
            PlaceViewport(0);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;   // a drag on a gap or on the empty sides scrolls too (it needs something to hit)
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = rowH;
            AddScrollbar(viewport);

            relayHost = MenuFooter.HostOf(RelaySettings.Url);
            // The rows end as far from the right edge as the rail starts from the left one. Only when a page is too long for the screen (a tuned row height) do
            // all pages give the scrollbar its gutter instead, so no row ever lies under it.
            BuildPages(decks, 0);
            // With room to spare the rail and the rows grow together (one factor, sized by the tallest page so no page starts to scroll because of it).
            float railHeight = Categories.Length * (t.railButton + t.rowGap), tallest = railHeight;
            foreach (var page in pages) tallest = Mathf.Max(tallest, page.sizeDelta.y);
            scale = PageScale.Fit(Root.rect.width - 2 * pad, viewport.rect.height, t.railWidth + t.railGap + t.minRowWidth, tallest, t.pageScaleMax);
            if (scale > 1) BuildPages(decks, 0);
            if (pages.Exists(page => page.sizeDelta.y * scale > viewport.rect.height + 0.01f)) BuildPages(decks, t.barGrab + t.barMargin + t.rowGap - pad);
            BuildRail(railX, pad + top + size.Gap);
            Select(Mathf.Clamp(remembered, 0, Categories.Length - 1));
            Refresh();
            Root.SetAsLastSibling();
        }

        // One button per category, stacked on the left under the title.
        private void BuildRail(float x, float top)
        {
            for (int i = 0; i < Categories.Length; i++)
            {
                int index = i;
                var button = Ui.Button(Root, "Cat_" + Categories[i], Categories[i], ButtonStyle.Neutral, () => Select(index), size.ButtonLabel);
                ((RectTransform)button.transform).At(x, top + i * (t.railButton + t.rowGap) * scale, t.railWidth * scale, t.railButton * scale);
                Ui.AsPill(button.GetComponent<Image>());   // the rail is a column of pills
                railButtons.Add(button);
            }
        }

        // Shows one category's page (and only that one), at its top.
        public void Select(int index)
        {
            remembered = index;
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].gameObject.SetActive(i == index);
                Ui.Restyle(railButtons[i], i == index ? ButtonStyle.ChipOn : ButtonStyle.Neutral);
            }
            scroll.content = pages[index];
            scroll.verticalNormalizedPosition = 1;
            // The ScrollRect re-checks AutoHide only on a layout pass, so a short page would keep the bar of the long one until then.
            scrollbar.gameObject.SetActive(pages[index].sizeDelta.y * scale > viewport.rect.height + 0.01f);
        }

        public int SelectedCategory => remembered;

        // The open category lives in a static, so a test that opens another one hands it to the next test (and the next run): the settings guard of the tests puts it back.
        public static int RememberedCategory => remembered;
        public static void RememberCategoryForTests(int index) => remembered = index;
        public RectTransform Page(int index) => pages[index];
        public RectTransform Rail(int index) => (RectTransform)railButtons[index].transform;

        // A thin bar on the right edge in a wider grab area (LayoutTuning: barVisual, barGrab). AutoHide: it is gone when everything fits.
        private void AddScrollbar(RectTransform viewport)
        {
            var bar = Ui.Rect(Root, "Scrollbar");
            bar.anchorMin = new Vector2(1, 0); bar.anchorMax = new Vector2(1, 1); bar.pivot = new Vector2(1, 0.5f);
            bar.offsetMin = new Vector2(-(t.barGrab + t.barMargin), viewport.offsetMin.y);
            bar.offsetMax = new Vector2(-t.barMargin, viewport.offsetMax.y);
            scrollbarRect = bar;
            var track = Ui.Image(bar, "Track", Ui.WithAlpha(theme.raised, 0.6f));
            track.raycastTarget = false;
            track.rectTransform.anchorMin = new Vector2(0.5f, 0); track.rectTransform.anchorMax = new Vector2(0.5f, 1);
            track.rectTransform.sizeDelta = new Vector2(t.barVisual, 0);
            var area = Ui.Rect(bar, "SlidingArea").Fill();
            var handle = Ui.Image(area, "Handle", Color.clear);   // the grab area; the thumb inside it is narrower
            handle.rectTransform.anchorMin = Vector2.zero; handle.rectTransform.anchorMax = Vector2.one;
            handle.rectTransform.offsetMin = handle.rectTransform.offsetMax = Vector2.zero;
            var thumb = Ui.Image(handle.rectTransform, "Thumb", theme.focus);
            thumb.raycastTarget = false;
            thumb.rectTransform.anchorMin = new Vector2(0.5f, 0); thumb.rectTransform.anchorMax = new Vector2(0.5f, 1);
            thumb.rectTransform.sizeDelta = new Vector2(t.barVisual, 0);
            scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.transition = Selectable.Transition.None;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        // ---- what is on the screen ----

        // Every page, with rows that end `right` units from the right edge of the screen (built again: the pages of an earlier pass are thrown away).
        private void BuildPages(int decks, float right)
        {
            foreach (var page in pages) { page.SetParent(null, false); Ui.Discard(page.gameObject); }
            pages.Clear();
            refreshers.Clear();
            content = null;
            PlaceViewport(right);
            width = viewport.rect.width / scale;
            Build(decks);
        }

        // The rail and the rows' panel as one group, centred in the room that is left once the panel is capped at contentMaxWidth page units; `gutter` takes room from
        // the right end of the rows for the scrollbar of a page that is too long. Sets railX, the viewport, the panel behind it and the scrollbar.
        private float railX;
        private float pad;
        private RectTransform contentPanel, scrollbarRect;

        private void PlaceViewport(float gutter)
        {
            float rootW = Root.rect.width, railW = (t.railWidth + t.railGap) * scale;
            float rows = Mathf.Max(0, Mathf.Min(rootW - 2 * pad - railW, t.contentMaxWidth * scale));
            railX = pad + Mathf.Max(0, (rootW - 2 * pad - railW - rows) / 2);
            float left = railX + railW, rightEdge = left + rows;
            viewport.offsetMin = new Vector2(left, viewport.offsetMin.y);
            viewport.offsetMax = new Vector2(-(rootW - rightEdge + gutter), viewport.offsetMax.y);
            float grow = Mathf.Min(12, pad / 2);
            contentPanel.offsetMin = new Vector2(left - grow, viewport.offsetMin.y - grow);
            contentPanel.offsetMax = new Vector2(-(rootW - rightEdge - grow), viewport.offsetMax.y + grow);
            if (scrollbarRect != null)
            {
                scrollbarRect.offsetMax = new Vector2(-(rootW - rightEdge) - t.barMargin, scrollbarRect.offsetMax.y);
                scrollbarRect.offsetMin = new Vector2(scrollbarRect.offsetMax.x - t.barGrab, scrollbarRect.offsetMin.y);
            }
        }

        private void Build(int decks)
        {
            Section("Sound");
            Slider("Slider_Music", "Music", () => AudioLibrary.MusicVolume, v => AudioLibrary.MusicVolume = v);
            Slider("Slider_Effects", "Effects", () => AudioLibrary.EffectsVolume, v => AudioLibrary.EffectsVolume = v);
            Slider("Slider_Ui", "UI", () => AudioLibrary.UiVolume, v => AudioLibrary.UiVolume = v);
            Switch("Set_MuteAll", "Mute all", () => !GameSettings.Sound, on => GameSettings.Sound = !on);

            Section("Display");
            Cycle("Set_Speed", "Animation speed", () => AnimationSpeed.Name, () => AnimationSpeed.Next());
            Switch("Set_ReduceFx", "Reduce shake and flashes", () => ResponseSettings.ReduceFx, on => ResponseSettings.ReduceFx = on);
            if (compact) Switch("Set_KeepAwake", "Keep the screen awake during duels", () => GameSettings.KeepAwake, on => GameSettings.KeepAwake = on);
            else Cycle("Set_Fullscreen", "Window", () => GameSettings.Fullscreen ? "Fullscreen" : "Windowed", () => GameSettings.Fullscreen = !GameSettings.Fullscreen);

            Section("Performance");
            Cycle("Set_Bloom", "Bloom", BloomValue, () => PostFxSettings.SetBloom(!PostFxSettings.BloomSetting(compact)));
            Switch("Set_Saver", "Battery saver", () => GameSettings.BatterySaver, on => { if (on) GameSettings.EnableBatterySaver(); else GameSettings.DisableBatterySaver(); });
            saverNote = Note("SaverNote", 2);
            Cycle("Set_FrameRate", "Frame rate", () => GameSettings.DuelFps + " fps", () => GameSettings.DuelFps = GameSettings.DuelFps == 30 ? 60 : 30);
            Note("FrameRateNote", 1).text = "Menus always run at 30 fps.";

            Section("Gameplay");
            Switch("Set_Ask", "Ask before responding", () => ResponseSettings.AskDefault, on => ResponseSettings.AskDefault = on);
            Cycle("Set_ClearMuted", "Clear muted prompts", () => ResponseSettings.MutedCount == 0 ? "None muted" : ResponseSettings.MutedCount + " muted", ResponseSettings.ClearMuted);
            Switch("Set_Log", "Show log", () => GameSettings.ShowLog, on => GameSettings.ShowLog = on);

            Section("Online");
            Cycle("Set_Online", "Online settings", () => RelaySettings.Key != "" ? "Key saved" : "Key not set", () => OnlineSettingsPanel.Open(Root, Refresh));

            Section("About");
            Info("About_Version", "Version", "v" + GameInfo.Version);
            Info("About_Build", "Build", ShortBuild());
            Info("About_Relay", "Relay", relayHost == "" ? "not set" : relayHost);
            Info("About_Decks", "Decks", decks.ToString());
            y += t.sectionGap - t.rowGap;
            var reset = Ui.Button(content, "Set_Reset", "Reset settings to defaults", ButtonStyle.Danger, AskReset, labelSize);
            ((RectTransform)reset.transform).At(0, y, width, rowH);
            y += rowH + t.sectionGap;
            FinishPage();
        }

        private static string ShortBuild()
        {
            string identity = BuildIdentity.Current ?? "";
            return identity.Length > 8 ? identity.Substring(0, 8) : identity;
        }

        private string BloomValue()
        {
            bool setting = PostFxSettings.BloomSetting(compact);
            bool active = PostFxSettings.BloomActive(setting, ResponseSettings.ReduceFx, DuelController.EffectsEnabled);
            return active ? "On" : setting ? "Off (reduced)" : "Off";
        }

        // ---- row builders (each adds its row at the running y and, when its value can change, a refresher) ----

        // A new page for the next category: the rows that follow are built into it from y = 0. It has a canvas of its own: scrolling moves that canvas, so the
        // screen's canvas is not re-batched on every frame of a drag.
        private void Section(string title)
        {
            FinishPage();
            content = Ui.Rect(viewport, "Page_" + title);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, 1);   // against the rail, not centred in a wide pane
            content.localScale = new Vector3(scale, scale, 1);
            content.gameObject.AddComponent<Canvas>();
            content.gameObject.AddComponent<GraphicRaycaster>();
            pages.Add(content);
            y = 0;
        }

        private void FinishPage()
        {
            if (content != null) content.sizeDelta = new Vector2(width, y);
        }

        // A button row: the label on the left, the value on the right.
        private (Button button, TextMeshProUGUI value) Row(string name, string label, UnityAction onClick)
        {
            var button = Ui.Button(content, name, label, ButtonStyle.Neutral, onClick, labelSize);
            ((RectTransform)button.transform).At(0, y, width, rowH);
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.rectTransform.offsetMin = new Vector2(16, 0);
            text.rectTransform.offsetMax = new Vector2(-(width * t.valueShare + 16), 0);
            var value = Ui.Text(button.transform, "Value", "", labelSize, theme.text, theme.bodyBold, TextAlignmentOptions.MidlineRight);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            value.overflowMode = TextOverflowModes.Ellipsis;
            value.rectTransform.anchorMin = new Vector2(1, 0); value.rectTransform.anchorMax = new Vector2(1, 1); value.rectTransform.pivot = new Vector2(1, 0.5f);
            value.rectTransform.sizeDelta = new Vector2(width * t.valueShare, 0);
            value.rectTransform.anchoredPosition = new Vector2(-16, 0);
            y += rowH + t.rowGap;
            return (button, value);
        }

        private void Switch(string name, string label, Func<bool> get, Action<bool> set)
        {
            var (button, value) = Row(name, label, null);
            button.onClick.AddListener(() => { set(!get()); Refresh(); });
            refreshers.Add(() => { bool on = get(); value.text = on ? "On" : "Off"; value.color = on ? theme.focus : theme.text; });
        }

        private void Cycle(string name, string label, Func<string> get, Action next)
        {
            var (button, value) = Row(name, label, null);
            button.onClick.AddListener(() => { next(); Refresh(); });
            refreshers.Add(() => value.text = get());
        }

        private void Info(string name, string label, string value)
        {
            var left = Ui.Text(content, name, label, labelSize, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineLeft);
            left.textWrappingMode = TextWrappingModes.NoWrap;
            left.rectTransform.At(16, y, width * 0.4f, rowH * 0.7f);
            var right = Ui.Text(content, name + "_Value", value, labelSize, theme.text, theme.bodyBold, TextAlignmentOptions.MidlineRight);
            right.textWrappingMode = TextWrappingModes.NoWrap;
            right.overflowMode = TextOverflowModes.Ellipsis;
            right.rectTransform.At(width * 0.4f + 16, y, width * 0.6f - 32, rowH * 0.7f);
            y += rowH * 0.7f + t.rowGap;
        }

        private TextMeshProUGUI Note(string name, int lines)
        {
            float h = lines * size.LineHeight(size.Note);
            var text = Ui.Text(content, name, "", size.Note, theme.muted, theme.bodyFont, TextAlignmentOptions.TopLeft);
            text.rectTransform.At(16, y - t.rowGap + 4, width - 32, h);
            y += h + 4;
            return text;
        }

        // A label with its percentage above, the slider (the whole row takes the drag) below.
        private void Slider(string name, string label, Func<float> get, Action<float> set)
        {
            float labelH = size.LineHeight(labelSize);
            var text = Ui.Text(content, name + "_Label", label, labelSize, theme.text, theme.bodyFont, TextAlignmentOptions.MidlineLeft);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.At(16, y, width * 0.5f, labelH);
            var percent = Ui.Text(content, name + "_Percent", "", labelSize, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineRight);
            percent.textWrappingMode = TextWrappingModes.NoWrap;
            percent.rectTransform.At(width * 0.5f, y, width * 0.5f - 16, labelH);
            var slider = Ui.VolumeSlider(content, name, 8, y + labelH, width - 16, rowH, get(), v => { set(v); percent.text = Percent(v); });
            percent.text = Percent(get());
            refreshers.Add(() => { slider.SetValueWithoutNotify(get()); percent.text = Percent(get()); });
            y += labelH + rowH + t.rowGap;
        }

        private static string Percent(float v) => Mathf.RoundToInt(v * 100) + "%";

        // ---- behaviour ----

        // Every value and label from what is saved (after anything changed a setting).
        public void Refresh()
        {
            foreach (var refresher in refreshers) refresher();
            saverNote.text = GameSettings.SaverChanges(compact);
        }

        // 0 = the top, 1 = the end (the keyboard and the screenshots).
        public void ScrollTo(float normalized) => scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(normalized);

        public void Close()
        {
            if (dialog.Kind != DeckModal.None) { dialog.Close(); return; }
            Back?.Invoke();
        }

        public void AskReset()
        {
            if (dialog.Kind != DeckModal.None) return;
            dialog.Open(DeckModal.ClearConfirm, "Reset settings?", "Every setting goes back to its default. Your decks and the friends key stay as they are.", "RESET", ButtonStyle.Danger, 3, ConfirmReset);
        }

        private void ConfirmReset()
        {
            dialog.Close();
            GameSettings.ResetAll();
            Refresh();
        }
    }
}
