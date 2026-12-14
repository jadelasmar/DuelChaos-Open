using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The relay address and the friends key, in one panel that the online lobby and the shared settings panel both open.
    // The key is typed into a masked field, saved to PlayerPrefs, and never shown again: the field is empty after a save and says only whether a key is
    // saved. It is never logged, never in a message and never in a screenshot.
    public sealed class OnlineSettingsPanel
    {
        public readonly RectTransform Root;
        private readonly TMP_InputField addressField, keyField;
        private readonly TextMeshProUGUI status, keyState;
        private readonly Button clearButton;
        private readonly Action closed;

        // layer: a rect that fills the screen (the safe area); the panel gets a scrim of its own and is discarded by Back.
        public static OnlineSettingsPanel Open(RectTransform layer, Action closed = null)
        {
            var holder = MenuLayout.Screen(layer, "OnlineSettingsScreen");   // a whole screen of its own: opaque, takes every click
            var panel = new OnlineSettingsPanel(holder, () => { Ui.Discard(holder.gameObject); closed?.Invoke(); });
            holder.SetAsLastSibling();
            return panel;
        }

        private OnlineSettingsPanel(RectTransform holder, Action closed)
        {
            this.closed = closed;
            var theme = Ui.Theme;
            var size = MenuLayout.Current;
            float width = 2 * size.ButtonWidth + size.ColumnGap, bh = size.ButtonHeight, lineH = size.LineHeight(size.Body), headH = size.LineHeight(size.Heading);
            float half = (width - size.Gap) / 2;
            float height = headH + size.Gap + 2 * (lineH + bh + size.Gap) + lineH + size.Gap + bh;
            var column = size.Column(holder, width, height, "OnlineSettings");
            Root = (RectTransform)column.parent;

            Ui.Text(column, "Heading", "ONLINE SETTINGS", size.Heading, theme.text, theme.headingFont, TextAlignmentOptions.Center).rectTransform.At(0, 0, width, headH);
            float y = headH + size.Gap;
            Ui.Text(column, "L_Address", "Relay address", size.Body, theme.muted, theme.bodyFont).rectTransform.At(0, y, width, lineH);
            addressField = Ui.Input(column, "AddressInput", RelaySettings.DefaultUrl, size.Field);
            ((RectTransform)addressField.transform).At(0, y + lineH, width, bh);
            addressField.text = RelaySettings.Url;
            y += lineH + bh + size.Gap;

            keyState = Ui.Text(column, "L_Key", "", size.Body, theme.muted, theme.bodyFont);
            keyState.rectTransform.At(0, y, width, lineH);
            keyField = Ui.Input(column, "KeyInput", "Type the key your friend gave you", size.Field);
            ((RectTransform)keyField.transform).At(0, y + lineH, width, bh);
            keyField.contentType = TMP_InputField.ContentType.Password;   // masked; ForceLabelUpdate below applies it to the label
            keyField.inputType = TMP_InputField.InputType.Password;
            keyField.ForceLabelUpdate();
            y += lineH + bh + size.Gap;

            status = Ui.Text(column, "Status", "", size.Body, theme.muted, theme.bodyFont, TextAlignmentOptions.Center);
            status.rectTransform.At(0, y, width, lineH);
            y += lineH + size.Gap;
            float third = (width - 2 * size.Gap) / 3;
            ((RectTransform)Ui.Button(column, "SaveButton", "Save", ButtonStyle.Primary, Save, size.ButtonLabel).transform).At(0, y, third, bh);
            clearButton = Ui.Button(column, "ClearKeyButton", "Clear key", ButtonStyle.Danger, ClearKey, size.ButtonLabel);
            ((RectTransform)clearButton.transform).At(third + size.Gap, y, third, bh);
            ((RectTransform)Ui.Button(column, "BackButton", "Back", ButtonStyle.Neutral, Back, size.ButtonLabel).transform).At(2 * (third + size.Gap), y, third, bh);
            Refresh();
        }

        private void Refresh()
        {
            bool saved = RelaySettings.Key != "";
            keyState.text = saved ? "Friends key: saved (hidden). Type a new one to replace it." : "Friends key: not set";
            Ui.Restyle(clearButton, saved ? ButtonStyle.Danger : ButtonStyle.Disabled);
        }

        // An empty address goes back to the public relay; an empty key field keeps the saved key (use Clear key to remove it).
        public void Save()
        {
            RelaySettings.Url = addressField.text.Trim() == "" ? RelaySettings.DefaultUrl : addressField.text;
            addressField.text = RelaySettings.Url;
            if (keyField.text.Trim() != "") RelaySettings.Key = keyField.text;
            keyField.text = "";   // the key is never shown again
            status.color = Ui.Theme.you;
            status.text = RelaySettings.Current.Complete ? "Saved." : "Saved. The friends key is still missing.";
            Refresh();
        }

        public void ClearKey()
        {
            RelaySettings.Key = "";
            keyField.text = "";
            status.color = Ui.Theme.muted;
            status.text = "The friends key was removed.";
            Refresh();
        }

        private void Back() => closed?.Invoke();
    }
}
