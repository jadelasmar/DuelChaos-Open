using System.Linq;
using DuelChaos.Engine;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The slim prompt bar (choosing cards that lie on the board): where it rests and how its parts are packed.
    public partial class PromptView
    {
        private void BuildBar()
        {
            bar.gameObject.SetActive(true);
            // At the bottom edge, big and easy to read. When the cards to pick are in YOUR hand (a discard), the bar would cover them, so it
            // sits on the centre line of the board instead (between the two monster rows).
            bool handPick = prompt.Cards.Any(c => c.Zone == Zone.Hand);
            float rootHeight = root.rect.height;
            float barY = SafeLayout.BarY(rootHeight, handPick, BarH, BarMargin, CentreLine != null ? CentreLine() : -1);
            // On a phone the board is narrower than a desktop's (the HUD column and the card viewer lie outside it): the bar is as wide as fits it.
            var (barX, barWidth) = SafeLayout.BarSpan(boardLeft, boardWidth, BarW, BarMargin + 2);
            bar.At(barX, barY, barWidth, BarH);
            LayoutTuning.Report("prompts.barWidth", barWidth);
            barText.text = Decider() + prompt.Text + (prompt.IsResponse ? "  Can respond: " + CardNames() : "");
            barCancel.gameObject.SetActive(prompt.CanCancel);   // before anything happened: go back (the summon or activation is dropped)
            bool response = prompt.IsResponse;
            barMuteCards.gameObject.SetActive(response);
            barMuteAll.gameObject.SetActive(response);
            barCount.gameObject.SetActive(!response);
            LayoutBar(barWidth, response, prompt.CanCancel);
            if (response) Ui.SetLabel(barMuteCards, prompt.Cards.Count == 1 ? "Don't ask for this card" : "Don't ask for these");
            pickViews = new CardView[0];
            pickRow = bar;   // (marks "a pick prompt is open")
            RefreshPicks();
        }

        // The buttons of the bar are packed against its right edge, the question takes the rest of the width (it shrinks to fit: Ui.AutoSize).
        private void LayoutBar(float width, bool response, bool cancel)
        {
            const float Edge = 8, Gap = 10, TextLeft = 22;
            float x = width - Edge;
            void Place(Transform item, float w, float y = 12, float h = 48)
            {
                x -= w;
                ((RectTransform)item).At(x, y, w, h);
                x -= Gap;
            }
            Place(bar.Find("PeekButton"), 84);
            Place(barConfirm.transform, 112);
            if (cancel) Place(barCancel.transform, 104);
            if (response)
            {
                Place(barMuteAll.transform, 130);
                Place(barMuteCards.transform, 190);
            }
            else Place(barCount.transform, 110, 14, 44);
            barText.rectTransform.At(TextLeft, 14, Mathf.Max(0, x + Gap - TextLeft - Gap), 44);
            if (!HudView.Compact) return;
            // On a phone every button of the bar takes a tap a little taller than it looks (like the gear button); the gaps between them stay.
            float pad = -LayoutTuning.Current.touch.barTapPad;
            foreach (var button in new[] { barCancel, barConfirm, barMuteCards, barMuteAll, bar.Find("PeekButton").GetComponent<Button>() })
                button.targetGraphic.raycastPadding = new Vector4(0, pad, 0, pad);
        }
    }
}
