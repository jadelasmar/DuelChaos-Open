using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // A private look (Inspection, Copper Keeper; Prompt.IsLook): the card is shown face-up and large to the one seat that is asked, with a single OK that is a 64-unit tap.
    // The screen of any other seat never opens it (DuelController shows a question only to its own seat). The card is shown even when the board hides it (a Set card of the opponent).
    public partial class PromptView
    {
        private const float LookCardScale = 0.5f, LookRowHeight = 64;

        private void BuildLook()
        {
            Title("Look at this card");   // (short: the dialog stays clear of the phase buttons on a phone)
            Subtitle(Decider() + prompt.Text);
            var row = Row(436 * LookCardScale);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            MiniCard(row, prompt.Cards[0], LookCardScale, () => { }, "LookCard", revealed: true);
            var buttons = Row(LookRowHeight);
            RowButton(buttons, "OK", ButtonStyle.Primary, () => send(e => e.AnswerOption(0)));
        }
    }
}
