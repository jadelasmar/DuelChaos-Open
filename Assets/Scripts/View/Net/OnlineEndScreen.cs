using System;
using TMPro;
using UnityEngine;

namespace DuelChaos.View
{
    // The end of an online game that the player did not choose (the host left, the relay went away, the room closed ...): a cover above everything with the
    // reason in a plain sentence, what to do next, and one button back to the start screen. The session is already closed when this shows.
    public sealed class OnlineEndScreen
    {
        public readonly GameObject Cover;

        public OnlineEndScreen(RectTransform screen, string reason, string help, Action back)
        {
            var theme = Ui.Theme;
            var size = MenuLayout.Current;
            var rect = MenuLayout.Screen(screen, "OnlineEnd", theme.Scrim(0.95f));
            Cover = rect.gameObject;
            float width = 2 * size.ButtonWidth + size.ColumnGap, headH = size.LineHeight(size.Heading), reasonH = 2 * size.LineHeight(size.Heading), helpH = 2 * size.LineHeight(size.Body);
            var column = size.Column(rect, width, headH + size.Gap + reasonH + size.Gap + helpH + size.Gap + size.ButtonHeight);
            Ui.Text(column, "Heading", "GAME ENDED", size.Heading, theme.danger, theme.headingFont, TextAlignmentOptions.Center).rectTransform.At(0, 0, width, headH);
            Ui.Text(column, "Reason", reason, size.Heading, theme.text, theme.bodyBold, TextAlignmentOptions.Center).rectTransform.At(0, headH + size.Gap, width, reasonH);
            Ui.Text(column, "Help", help, size.Body, theme.muted, theme.bodyFont, TextAlignmentOptions.Center).rectTransform.At(0, headH + 2 * size.Gap + reasonH, width, helpH);
            ((RectTransform)Ui.Button(column, "BackToStartButton", "Back to start", ButtonStyle.Primary, () => back(), size.ButtonLabel).transform)
                .At((width - size.ButtonWidth) / 2, headH + 3 * size.Gap + reasonH + helpH, size.ButtonWidth, size.ButtonHeight);
            rect.SetAsLastSibling();
        }
    }
}
