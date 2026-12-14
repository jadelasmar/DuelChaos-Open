using System;
using TMPro;
using UnityEngine;

namespace DuelChaos.View
{
    public enum DeckModal { None, Rename, DeleteConfirm, ClearConfirm, Message }

    // The dialog of the deck screens (rename with a text field, a yes / no question, a message), over a scrim that takes the clicks the screen would.
    // One at a time. The deck list and the deck editor each own one; what the primary button does is the caller's.
    public sealed class DeckDialog
    {
        private readonly RectTransform root;
        private readonly MenuLayout size;
        private readonly UiTheme theme;
        private readonly float pad;
        private GameObject modalRoot;
        private TextMeshProUGUI body;
        private TMP_InputField field;

        public DeckDialog(RectTransform root, MenuLayout size, UiTheme theme, float pad)
        {
            this.root = root; this.size = size; this.theme = theme; this.pad = pad;
        }

        public DeckModal Kind { get; private set; }
        public string BodyText => body != null ? body.text : "";
        public string FieldText => field != null ? field.text : "";

        public void SetBody(string text) { if (body != null) body.text = text; }

        // accept = the primary button (and Enter in the field). fieldText != null makes it a rename dialog.
        public void Open(DeckModal kind, string title, string text, string primary, ButtonStyle primaryStyle, int bodyLines, Action accept, string fieldText = null, bool cancelButton = true)
        {
            if (modalRoot != null) Close();
            Kind = kind;
            float width = root.rect.width;
            float gap = size.Gap, titleH = size.LineHeight(size.Heading), bodyH = bodyLines * size.LineHeight(size.Body), button = size.ButtonHeight;
            float dialogW = Mathf.Min(2 * size.ButtonWidth + gap + 2 * pad, width - 2 * pad), contentW = dialogW - 2 * pad;
            float contentH = titleH + gap + bodyH + gap + (fieldText != null ? button + gap : 0) + button;

            var layer = Ui.Rect(root, "ModalLayer").Fill();
            modalRoot = layer.gameObject;
            Ui.Image(layer, "Scrim", theme.Scrim(0.7f)).rectTransform.Fill();   // takes the clicks the screen would
            var dialog = Ui.Panel(layer, "Dialog", PanelKind.Solid, 1.35f).rectTransform;   // e2: a dialog floats over everything
            bool top = fieldText != null;   // a name is typed: the dialog stays in the upper part, out of the way of a phone's keyboard
            dialog.anchorMin = dialog.anchorMax = dialog.pivot = new Vector2(0.5f, top ? 1 : 0.5f);
            dialog.anchoredPosition = new Vector2(0, top ? -pad : 0);
            dialog.sizeDelta = new Vector2(dialogW, contentH + 2 * pad);
            var content = Ui.Rect(dialog, "DialogContent").At(pad, pad, contentW, contentH);

            float y = 0;
            Ui.Text(content, "ModalTitle", title, size.Heading, theme.text, theme.headingFont, TextAlignmentOptions.MidlineLeft).rectTransform.At(0, y, contentW, titleH);
            y += titleH + gap;
            body = Ui.Text(content, "ModalBody", text, size.Body, theme.text, theme.bodyFont, TextAlignmentOptions.TopLeft);
            body.rectTransform.At(0, y, contentW, bodyH);
            y += bodyH + gap;
            if (fieldText != null)
            {
                field = Ui.Input(content, "RenameField", "Deck name", size.Field);
                ((RectTransform)field.transform).At(0, y, contentW, button);
                field.characterLimit = DeckStore.MaxNameLength;
                field.text = fieldText;
                field.onSubmit.AddListener(_ => accept());
                if (Application.isPlaying) field.ActivateInputField();
                y += button + gap;
            }

            float half = (contentW - gap) / 2;
            var primaryButton = Ui.Button(content, "ModalPrimary", primary, primaryStyle, () => accept(), size.ButtonLabel);
            if (!cancelButton) ((RectTransform)primaryButton.transform).At((contentW - size.ButtonWidth) / 2, y, size.ButtonWidth, button);
            else
            {
                ((RectTransform)primaryButton.transform).At(half + gap, y, half, button);
                var cancel = Ui.Button(content, "ModalCancel", "CANCEL", ButtonStyle.Neutral, Close, size.ButtonLabel).AsCancel();
                ((RectTransform)cancel.transform).At(0, y, half, button);
            }
            layer.SetAsLastSibling();
        }

        public void Close()
        {
            if (modalRoot == null) return;
            Ui.Discard(modalRoot);
            modalRoot = null; body = null; field = null;
            Kind = DeckModal.None;
        }
    }
}
