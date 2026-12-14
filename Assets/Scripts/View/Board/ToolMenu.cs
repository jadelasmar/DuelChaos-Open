using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // ONE small button in the top row of the YOU plate (HudView.DevStrip; Jad's phone test, 2026-11-17: four buttons there wrapped their labels and
    // covered "TEAM 1 · YOU"). It opens a list above it; a tap on an entry closes the list. The Card Lab puts CLEAR and DRAW 5 there in every build;
    // development builds add STYLE and DEBUG (DebugPanel).
    public class ToolMenu
    {
        private const float ListWidth = 200, RowHeight = 48, RowGap = 6, ListPad = 8, MinTap = 48;
        private readonly RectTransform list;

        public ToolMenu(RectTransform screen, RectTransform strip, string label, int rows)
        {
            var theme = Ui.Theme;
            list = MakeList(screen, strip, theme, rows);
            var button = Ui.Button(strip, "DevToggle", label, ButtonStyle.Secondary, Toggle, 18);
            ((RectTransform)button.transform).Fill();
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.rectTransform.Fill();   // the strip is one line of the smallest text high: the label takes all of it
            text.textWrappingMode = TextWrappingModes.NoWrap;
            if (HudView.Compact) button.targetGraphic.raycastPadding = new Vector4(0, -(MinTap - strip.rect.height) / 2, 0, -(MinTap - strip.rect.height) / 2);   // a tap target, though it looks one line high
        }

        public Button AddRow(string name, string label, int index, UnityEngine.Events.UnityAction onClick)
        {
            var button = Ui.Button(list, name, label, ButtonStyle.Secondary, () => { list.gameObject.SetActive(false); onClick(); }, 18);
            ((RectTransform)button.transform).At(ListPad, ListPad + index * (RowHeight + RowGap), list.rect.width - 2 * ListPad, RowHeight);
            button.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode = TextWrappingModes.NoWrap;
            return button;
        }

        public void Toggle()
        {
            list.gameObject.SetActive(!list.gameObject.activeSelf);
            if (list.gameObject.activeSelf) list.SetAsLastSibling();
        }

        // The list: its bottom-right corner 4 units above the top-right corner of the button, wherever the strip lies on the screen.
        private static RectTransform MakeList(RectTransform screen, RectTransform strip, UiTheme theme, int rows)
        {
            var corners = new Vector3[4];
            strip.GetWorldCorners(corners);
            Vector2 corner = screen.InverseTransformPoint(corners[2]);
            float height = 2 * ListPad + rows * RowHeight + (rows - 1) * RowGap;
            float right = corner.x - screen.rect.xMin, top = screen.rect.yMax - corner.y;
            var box = Ui.Box(screen, "DevList", theme.panel, theme.foe).rectTransform.At(Mathf.Max(0, right - ListWidth), Mathf.Max(0, top - 4 - height), ListWidth, height);
            box.gameObject.SetActive(false);
            return box;
        }
    }
}
