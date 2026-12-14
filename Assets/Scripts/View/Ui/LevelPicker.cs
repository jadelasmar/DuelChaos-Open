using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The Level filter of the deck builder: a panel of toggle buttons (one per level, several may be on) under the button that opened it, over a clear layer that
    // closes it on any tap outside. Like DropdownList it is built when it opens and thrown away when it closes, so nothing exists while it is shut. A tap on a
    // level changes the filter at once and the panel stays open, so several levels can be picked in a row.
    public sealed class LevelPicker
    {
        private const int Columns = 6;

        private readonly RectTransform parent;
        private GameObject layer;

        public LevelPicker(RectTransform parent) { this.parent = parent; }

        public bool IsOpen => layer != null;

        // anchor: the Level button's rect in the parent's top-left coordinates. cell / gap / fontSize in canvas units.
        public void Open(Rect anchor, IReadOnlyList<string> levels, Func<string, bool> isOn, Action<string> toggle, float cell, float gap, float fontSize)
        {
            Close();
            var area = parent.rect;
            layer = Ui.Rect(parent, "LevelPickerLayer").Fill().gameObject;
            var catcher = Ui.Image(layer.transform, "Catcher", Color.clear);   // takes the tap outside the panel and closes it
            catcher.rectTransform.Fill();
            Ui.OnClick(catcher.gameObject, Close);

            int rows = (levels.Count + Columns - 1) / Columns, across = Mathf.Min(Columns, Mathf.Max(1, levels.Count));
            float pad = gap + 2, width = across * cell + (across - 1) * gap + 2 * pad, height = rows * cell + (rows - 1) * gap + 2 * pad;
            float x = Mathf.Clamp(anchor.x, 0, Mathf.Max(0, area.width - width - 8));
            float y = anchor.yMax + 4 + height > area.height ? Mathf.Max(0, anchor.y - 4 - height) : anchor.yMax + 4;
            var panel = Ui.Panel(layer.transform, "LevelPickerPanel", PanelKind.Solid, 1.35f).rectTransform.At(x, y, width, height);   // (e2: a popover floats higher than a panel)
            for (int i = 0; i < levels.Count; i++)
            {
                string level = levels[i];
                Button button = null;
                button = Ui.Button(panel, "Level" + level, level, isOn(level) ? ButtonStyle.Primary : ButtonStyle.Neutral, () =>
                {
                    toggle(level);
                    Ui.Restyle(button, isOn(level) ? ButtonStyle.Primary : ButtonStyle.Neutral);
                }, fontSize);
                ((RectTransform)button.transform).At(pad + i % Columns * (cell + gap), pad + i / Columns * (cell + gap), cell, cell);
            }
            layer.transform.SetAsLastSibling();
        }

        public void Close()
        {
            if (layer == null) return;
            Ui.Discard(layer);
            layer = null;
        }
    }
}
