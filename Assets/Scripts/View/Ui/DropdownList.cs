using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // A drop-down list: a panel of rows under the button that opened it, over a clear layer that closes it on any tap outside. Built when it opens and thrown
    // away when it closes, so nothing exists (and nothing runs) while it is shut. A long list scrolls. The rows are plain texts; the caller decides what a
    // choice does. Rows from `actionsFrom` on are drawn after a line (the actions of a deck menu after the decks).
    public sealed class DropdownList
    {
        private readonly RectTransform parent;
        private readonly UiTheme theme;
        private GameObject layer;

        public DropdownList(RectTransform parent, UiTheme theme) { this.parent = parent; this.theme = theme; }

        public bool IsOpen => layer != null;
        public int Rows { get; private set; }

        // anchor: the button's rect in the parent's top-left coordinates. fontSize and rowHeight are in canvas units.
        public void Open(Rect anchor, IReadOnlyList<string> texts, int selected, Action<int> chosen, float fontSize, float rowHeight, int actionsFrom = int.MaxValue, float minWidth = 0)
        {
            Close();
            Rows = texts.Count;
            var area = parent.rect;
            layer = Ui.Rect(parent, "DropdownLayer").Fill().gameObject;
            var catcher = Ui.Image(layer.transform, "Catcher", Color.clear);   // takes the tap outside the list and closes it
            catcher.rectTransform.Fill();
            Ui.OnClick(catcher.gameObject, Close);

            float width = Mathf.Max(anchor.width, minWidth), pad = rowHeight * 0.12f, line = actionsFrom < texts.Count ? 2 : 0;
            float wanted = texts.Count * rowHeight + 2 * pad + line, room = area.height - anchor.yMax - 2 * pad - 8;
            float height = Mathf.Min(wanted, Mathf.Max(rowHeight * 3, room));
            float x = Mathf.Min(anchor.x, area.width - width - 8);
            var panel = Ui.Panel(layer.transform, "DropdownPanel", PanelKind.Solid, 1.35f).rectTransform.At(x, anchor.yMax + 4, width, height);

            var viewport = Ui.Rect(panel, "Viewport").Fill(pad);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0, wanted - 2 * pad);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = rowHeight;

            float y = 0;
            for (int i = 0; i < texts.Count; i++)
            {
                if (i == actionsFrom)
                {
                    var rule = Ui.Image(content, "Rule", theme.line);
                    rule.raycastTarget = false;
                    rule.rectTransform.At(0, y, width - 2 * pad, 2);
                    y += 2;
                }
                int index = i;
                bool on = i == selected, action = i >= actionsFrom;
                var row = Ui.Image(content, "Option" + i, on ? Color.Lerp(theme.panel, theme.focus, 0.14f) : Color.clear);
                row.rectTransform.At(0, y, width - 2 * pad, rowHeight);
                var button = row.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = row;
                button.onClick.AddListener(() => { Close(); chosen(index); });
                var text = Ui.Text(row.transform, "Text", texts[i], fontSize, on ? theme.focus : action ? theme.text : theme.text, action ? theme.HeadingFor(fontSize) : theme.bodyFont, TextAlignmentOptions.MidlineLeft);
                text.font = action ? theme.HeadingFor(fontSize) : theme.bodyFont;
                text.fontSize = fontSize;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.rectTransform.offsetMin = new Vector2(rowHeight * 0.3f, 0);
                text.rectTransform.offsetMax = new Vector2(-rowHeight * 0.3f, 0);
                text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
                y += rowHeight;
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
