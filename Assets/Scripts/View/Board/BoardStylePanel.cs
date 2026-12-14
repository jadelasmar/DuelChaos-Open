#if DEVTOOLS || UNITY_EDITOR
// Dev tools: compiled into the Editor and development builds only (the build script sets DEVTOOLS). Release builds leave this file out.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The "Board Style" tuner (Jad, 2026-10-22; development builds only, opened from the STYLE button next to DEBUG): a slider for each number of the board's
    // look (UiTheme.board), live on the board. "Reset to defaults" puts back the values written in code. "Set as default" keeps the current values: in the
    // Editor it saves them into the UiTheme asset (so every later start uses them); in a build, which cannot write the asset, it copies them as text.
    public class BoardStylePanel
    {
        private readonly RectTransform panel;
        private readonly UiTheme theme;
        private readonly TextMeshProUGUI status;
        private readonly System.Collections.Generic.List<Row> rows = new System.Collections.Generic.List<Row>();

        private class Row
        {
            public Slider Slider;
            public TextMeshProUGUI Value;
            public float Min, Max;
            public Func<float> Get;
            public Action<float> Set;
        }

        public bool IsOpen => panel.gameObject.activeSelf;
        public void Toggle() => panel.gameObject.SetActive(!panel.gameObject.activeSelf);

        public BoardStylePanel(RectTransform screen, UiTheme theme, float x)
        {
            this.theme = theme;
            panel = Ui.Box(screen, "BoardStylePanel", theme.panel, theme.critical).rectTransform.At(x, 70, 318, 500);
            var title = Ui.Text(panel, "Title", "BOARD STYLE (dev builds only)", 15, theme.critical, theme.bodyBold);
            title.rectTransform.At(14, 10, 290, 22);

            var b = theme.board;
            AddRow("Glass (monster row, piles)", 0, 0.9f, () => b.glassFill, v => b.glassFill = v);
            AddRow("Glass (Spell & Trap)", 0, 0.9f, () => b.glassFillDark, v => b.glassFillDark = v);
            AddRow("Edge opacity at rest", 0, 1, () => b.edgeAlpha, v => b.edgeAlpha = v);
            AddRow("Outline width (px)", 0.5f, 4, () => b.outlineWidth, v => b.outlineWidth = v);
            AddRow("Label opacity", 0, 1, () => b.labelAlpha, v => b.labelAlpha = v);
            AddRow("Board tilt (degrees)", 0, 45, () => b.tilt, v => b.tilt = v);
            AddRow("Player-on-turn outline", 0, 1, () => b.activeAlpha, v => b.activeAlpha = v);
            AddRow("Turn glow fade (s)", 0.05f, 1.5f, () => b.activeFade, v => b.activeFade = v);

            var reset = Ui.Button(panel, "StyleReset", "Reset to defaults", ButtonStyle.Secondary, Reset, 16);
            ((RectTransform)reset.transform).At(14, 410, 290, 36);
            var save = Ui.Button(panel, "StyleSave", "Set as default", ButtonStyle.Primary, SetAsDefault, 16);
            ((RectTransform)save.transform).At(14, 452, 290, 36);
            status = Ui.Text(panel, "Status", "", 12, theme.muted, theme.bodyFont, TextAlignmentOptions.Center);
            status.rectTransform.At(14, 392, 290, 16);
            panel.gameObject.SetActive(false);
        }

        private void AddRow(string label, float min, float max, Func<float> get, Action<float> set)
        {
            float y = 40 + rows.Count * 39;
            var text = Ui.Text(panel, "L_" + label, label, 13, theme.muted, theme.labelFont);
            text.rectTransform.At(14, y, 210, 18);
            var value = Ui.Text(panel, "V_" + label, "", 13, theme.text, theme.bodyBold, TextAlignmentOptions.Right);
            value.rectTransform.At(224, y, 80, 18);
            var row = new Row { Value = value, Min = min, Max = max, Get = get, Set = set };
            row.Slider = Ui.VolumeSlider(panel, "S_" + label, 14, y + 16, 290, 20, Mathf.InverseLerp(min, max, get()), v =>
            {
                row.Set(Mathf.Lerp(row.Min, row.Max, v));
                row.Value.text = row.Get().ToString("0.00");
            });
            value.text = get().ToString("0.00");
            rows.Add(row);
        }

        private void Refresh()
        {
            foreach (var row in rows)
            {
                row.Slider.SetValueWithoutNotify(Mathf.InverseLerp(row.Min, row.Max, row.Get()));
                row.Value.text = row.Get().ToString("0.00");
            }
        }

        private void Reset()
        {
            theme.board.CopyFrom(new BoardStyle());
            Refresh();
            status.text = "Back to the values in code.";
        }

        private void SetAsDefault()
        {
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(theme);
            UnityEditor.AssetDatabase.SaveAssets();
            status.text = "Saved into UiTheme.asset.";
#else
            GUIUtility.systemCopyBuffer = JsonUtility.ToJson(theme.board, true);
            status.text = "A build cannot write UiTheme: the values are copied as text.";
#endif
        }
    }
}
#endif
