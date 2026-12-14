using TMPro;
using UnityEngine;

namespace DuelChaos.View
{
    // A bar that shows what is typed into a field while the phone's soft keyboard is open. The game runs in a GameActivity, which has no input bar of its own
    // above the keyboard, so a field under the keyboard would be typed into blind. The bar sits on the keyboard's top edge (TouchScreenKeyboard.area), or at
    // the top of the safe area when the system reports no height (many Android keyboards do). It is added when a field is selected and removed when it is
    // not, so nothing runs while nobody types; Update only touches the text when the text or the keyboard height changed.
    public sealed class KeyboardEcho : MonoBehaviour
    {
        public const float BarHeight = 56, TextSize = 22;

        private TMP_InputField field;
        private RectTransform bar;
        private TextMeshProUGUI text;
        private string shownText;
        private float shownKeyboard = -1;

        // The bar in canvas units (y down from the top of the canvas). keyboardPx: the keyboard's height in screen pixels, 0 when unknown.
        public static Rect BarRect(ScreenMetrics metrics, float keyboardPx)
        {
            float left = metrics.InsetLeft, width = metrics.SafeWidth;
            if (keyboardPx <= 0) return new Rect(left, metrics.InsetTop, width, BarHeight);
            float keyboardTop = metrics.Height - keyboardPx / metrics.Scale;
            return new Rect(left, Mathf.Max(metrics.InsetTop, keyboardTop - BarHeight), width, BarHeight);
        }

        public static void Show(TMP_InputField field)
        {
            if (field.TryGetComponent<KeyboardEcho>(out _)) return;
            field.gameObject.AddComponent<KeyboardEcho>().field = field;
        }

        public static void Hide(TMP_InputField field)
        {
            if (field.TryGetComponent<KeyboardEcho>(out var echo)) Destroy(echo);
        }

        private void Start()
        {
            var canvas = field.GetComponentInParent<Canvas>();
            if (canvas == null) { Destroy(this); return; }
            var theme = Ui.Theme;
            var box = Ui.Box(canvas.rootCanvas.transform, "KeyboardEcho", theme.bg, theme.focus);
            bar = box.rectTransform;
            bar.SetAsLastSibling();
            text = Ui.Text(bar, "Text", "", TextSize, theme.text, theme.bodyFont, TextAlignmentOptions.MidlineLeft);
            text.rectTransform.Fill(12);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            box.raycastTarget = text.raycastTarget = false;
        }

        private void Update()
        {
            if (bar == null) return;
            float keyboard = TouchScreenKeyboard.visible ? TouchScreenKeyboard.area.height : 0;
            if (keyboard != shownKeyboard)
            {
                shownKeyboard = keyboard;
                var rect = BarRect(ScreenMetrics.Current, keyboard);
                bar.At(rect.x, rect.y, rect.width, rect.height);
            }
            string typed = field.textComponent.text;   // what the field displays, so a password stays masked
            if (typed == shownText) return;
            shownText = typed;
            bool empty = string.IsNullOrEmpty(typed);
            text.color = empty ? Ui.Theme.muted : Ui.Theme.text;
            text.text = empty ? PlaceholderText() : typed + "|";
        }

        private string PlaceholderText() => field.placeholder is TMP_Text placeholder ? placeholder.text : "";

        private void OnDestroy()
        {
            if (bar != null) Ui.Discard(bar.gameObject);
        }
    }
}
