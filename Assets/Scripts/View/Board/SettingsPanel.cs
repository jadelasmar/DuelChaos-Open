using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The in-duel gear menu: only what is useful in a duel. The main menu's Settings is a full screen of its own (SettingsScreen);
    // both read and write the same saved settings. The panel handles every saved setting itself; the owner wires the rows that need the duel (Log, Sound,
    // Surrender) and listens to Changed.
    public sealed class SettingsPanel
    {
        public readonly RectTransform Root;
        public readonly Button SpeedItem, ReduceFxItem, BloomItem, AskItem, MutedItem, LogItem, SoundItem, SurrenderItem;
        public readonly Slider MusicSlider, EffectsSlider, UiSlider;
        public Action Changed;   // a setting was changed from this panel

        // Read when the panel is measured or built (never per frame).
        private static LayoutTuning.SettingsGroup Tuned => LayoutTuning.Current.settings;
        private static float RowWidth => Tuned.panelRow;
        private static float CompactRowGap => Tuned.panelRowGap;
        private static float CompactColumnGap => Tuned.panelColumnGap;
        private static float CompactLabelHeight => Tuned.panelLabelHeight;
        private static float Pad => Tuned.panelPad;
        private static float RowHeight => Tuned.panelRowHeight;
        private enum Kind { Plain, Slider, Action }

        private static readonly (string name, Kind kind)[] Rows =
        {
            ("Menu_Speed", Kind.Plain), ("Menu_ReduceFx", Kind.Plain), ("Menu_Log", Kind.Plain), ("Menu_Sound", Kind.Plain), ("Menu_Ask", Kind.Plain),
            ("Menu_Muted", Kind.Plain), ("Menu_Bloom", Kind.Plain),
            ("Slider_Music", Kind.Slider), ("Slider_Effects", Kind.Slider), ("Slider_Ui", Kind.Slider), ("Menu_Surrender", Kind.Action),
        };

        public static IReadOnlyList<string> RowNames()
        {
            var names = new List<string>();
            foreach (var row in Rows) names.Add(row.name);
            return names;
        }

        // A row is 64 high (a finger), so the panel has two columns: the plain rows on the left, the sliders and the last button on the right.
        private static void Place(Action<string, Kind, Rect> put, out Vector2 size)
        {
            float top = Pad, h = RowHeight, left = top, right = top;
            float x2 = Pad + RowWidth + CompactColumnGap;
            foreach (var (name, kind) in Rows)
            {
                if (kind == Kind.Plain)
                {
                    put(name, kind, new Rect(Pad, left, RowWidth, h));
                    left += h + CompactRowGap;
                }
                else
                {
                    float height = kind == Kind.Slider ? CompactLabelHeight + h : h;
                    put(name, kind, new Rect(x2, right, RowWidth, height));
                    right += height + CompactRowGap;
                }
            }
            size = new Vector2(2 * RowWidth + CompactColumnGap + 2 * Pad, Mathf.Max(left, right) - CompactRowGap + Pad);
        }

        public static Vector2 Size
        {
            get { Place((n, k, r) => { }, out var size); return size; }
        }

        public SettingsPanel(RectTransform parent, string name)
        {
            var size = Size;
            Root = Ui.Panel(parent, name, PanelKind.Glass, 1.35f).rectTransform.At(0, 0, size.x, size.y);

            var buttons = new Dictionary<string, Button>();
            var sliders = new Dictionary<string, Slider>();
            Place((rowName, kind, rect) =>
            {
                switch (kind)
                {
                    case Kind.Slider: sliders[rowName] = MakeSlider(rowName, rect); break;
                    case Kind.Action:
                        {
                            var button = Ui.Button(Root, rowName, "Surrender…", ButtonStyle.Danger, null, 16);
                            ((RectTransform)button.transform).At(rect.x, rect.y, rect.width, rect.height);
                            buttons[rowName] = button;
                            break;
                        }
                    default:
                        {
                            var button = Ui.Button(Root, rowName, "", ButtonStyle.Flat, null, 16);
                            ((RectTransform)button.transform).At(rect.x, rect.y, rect.width, rect.height);
                            buttons[rowName] = button;
                            break;
                        }
                }
            }, out _);

            Button B(string key) => buttons.TryGetValue(key, out var b) ? b : null;
            SpeedItem = B("Menu_Speed"); ReduceFxItem = B("Menu_ReduceFx"); BloomItem = B("Menu_Bloom"); AskItem = B("Menu_Ask"); MutedItem = B("Menu_Muted");
            LogItem = B("Menu_Log"); SoundItem = B("Menu_Sound"); SurrenderItem = B("Menu_Surrender");
            MusicSlider = sliders["Slider_Music"]; EffectsSlider = sliders["Slider_Effects"]; UiSlider = sliders["Slider_Ui"];

            Wire(SpeedItem, AnimationSpeed.Next);
            Wire(ReduceFxItem, () => ResponseSettings.ReduceFx = !ResponseSettings.ReduceFx);
            Wire(BloomItem, () => PostFxSettings.SetBloom(!PostFxSettings.BloomSetting(HudView.Compact)));
            Wire(AskItem, () => ResponseSettings.AskAlways = !ResponseSettings.AskAlways);   // this duel only; the default is in Settings
            Wire(MutedItem, ResponseSettings.ClearMuted);
            Refresh();
        }

        private void Wire(Button button, Action change)
        {
            if (button == null) return;
            button.onClick.AddListener(() => { change(); Refresh(); Changed?.Invoke(); });
        }

        private Slider MakeSlider(string rowName, Rect rect)
        {
            string label = rowName == "Slider_Music" ? "Music" : rowName == "Slider_Effects" ? "Effects" : "UI";
            float value = rowName == "Slider_Music" ? AudioLibrary.MusicVolume : rowName == "Slider_Effects" ? AudioLibrary.EffectsVolume : AudioLibrary.UiVolume;
            UnityAction<float> set = rowName == "Slider_Music" ? (UnityAction<float>)(v => AudioLibrary.MusicVolume = v)
                : rowName == "Slider_Effects" ? (v => AudioLibrary.EffectsVolume = v) : (v => AudioLibrary.UiVolume = v);
            var text = Ui.Text(Root, rowName + "_Label", label, 14, Ui.Theme.muted, Ui.Theme.labelFont);
            text.rectTransform.At(rect.x + 6, rect.y, RowWidth - 6, CompactLabelHeight);
            return Ui.VolumeSlider(Root, rowName, rect.x, rect.y + CompactLabelHeight, RowWidth, RowHeight, value, set);   // the whole 64-high box takes the drag
        }

        // Sets the labels from the saved settings (call it after anything else changed one of them).
        public void Refresh()
        {
            Label(SpeedItem, "Animation speed: " + AnimationSpeed.Name);
            Label(ReduceFxItem, "Reduce shake and flashes: " + (ResponseSettings.ReduceFx ? "on" : "off"));
            bool setting = PostFxSettings.BloomSetting(HudView.Compact);
            bool active = PostFxSettings.BloomActive(setting, ResponseSettings.ReduceFx, DuelController.EffectsEnabled);
            Label(BloomItem, "Bloom: " + (active ? "on" : setting ? "off (reduced)" : "off"));
            Label(AskItem, "Ask me to respond: " + (ResponseSettings.AskAlways ? "on" : "off"));
            Label(MutedItem, ResponseSettings.MutedCount == 0 ? "No card is muted" : $"Muted cards: {ResponseSettings.MutedCount} (click to ask again)");
        }

        private static void Label(Button button, string text)
        {
            if (button != null) Ui.SetLabel(button, text);
        }
    }
}
