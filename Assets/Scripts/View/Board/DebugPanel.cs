#if DEVTOOLS || UNITY_EDITOR
// Dev tools: compiled into the Editor and development builds only (the build script sets DEVTOOLS). Release builds leave this file out.
using System.Linq;
using DuelChaos.Engine;
using TMPro;
using UnityEngine;

namespace DuelChaos.View
{
    // Cheats for testing in the Editor and development builds only (DuelController checks Debug.isDebugBuild).
    // Every button calls a DuelEngine.Debug... method, so the view still never changes state itself.
    public class DebugPanel : MonoBehaviour
    {
        private CardLab lab;
        public CardLab Lab => lab;
        private DuelController duel;
        private RectTransform panel;
        private TextMeshProUGUI cardName;
        private TMP_InputField lifeInput;
        private BoardStylePanel styleTuner;
        private int cardIndex;
        private ToolMenu tools;

        // The DEV button's list (ToolMenu): STYLE, DEBUG, and the Card Lab's CLEAR and DRAW 5.
        public void ToggleList() => tools.Toggle();

        public void Build(RectTransform screen, RectTransform strip, DuelController controller)
        {
            duel = controller;
            var theme = Ui.Theme;

            // The Board Style tuner: its panel left of the DEBUG panel.
            styleTuner = new BoardStylePanel(screen, theme, HudView.CanvasWidth - 350 + 16 - 334);
            tools = new ToolMenu(screen, strip, "DEV", 4);
            tools.AddRow("StyleToggle", "STYLE", 0, styleTuner.Toggle);
            tools.AddRow("DebugToggle", "DEBUG", 1, () => panel.gameObject.SetActive(!panel.gameObject.activeSelf));

            // The Card Lab of the test lab (the picker on empty zones, CLEAR, DRAW 5): made here, switched on when the test lab starts.
            lab = new CardLab(screen, tools, 2, controller);

            panel = Ui.Box(screen, "DebugPanel", theme.panel, theme.foe).rectTransform.At(HudView.CanvasWidth - 350 + 16, 430, 318, 420);
            var title = Ui.Text(panel, "Title", "DEBUG (dev builds only)", 15, theme.foe, theme.bodyBold);
            title.rectTransform.At(14, 10, 290, 22);

            // Add a card to the viewer's hand.
            Small(panel, "<", 14, 42, 36, () => CycleCard(-1));
            cardName = Ui.Text(panel, "CardName", "", 17, theme.text, theme.labelFont, TextAlignmentOptions.Center);
            cardName.rectTransform.At(54, 42, 210, 36);
            Small(panel, ">", 268, 42, 36, () => CycleCard(1));
            Small(panel, "Add to my hand", 14, 84, 290, () =>
                duel.SendLive(e => e.DebugAddToHand(duel.Viewer, NewCard(cardIndex))));

            // Set LP: type any number (card tests need 100 or 700) or step it by 500 with - / +, then give it to your team or the other team.
            Small(panel, "-", 14, 136, 36, () => ChangeLife(-500));
            lifeInput = Ui.Input(panel, "DebugLife", "LP", 20);
            ((RectTransform)lifeInput.transform).At(54, 136, 210, 36);
            lifeInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            lifeInput.textComponent.alignment = TextAlignmentOptions.Center;
            Small(panel, "+", 268, 136, 36, () => ChangeLife(500));
            Small(panel, "Set my LP", 14, 178, 142, () => duel.SendLive(e => e.DebugSetLifePoints(duel.Viewer.Team, Life())));
            Small(panel, "Set foe LP", 162, 178, 142, () => duel.SendLive(e => e.DebugSetLifePoints(e.OpposingTeam(duel.Viewer.Team), Life())));

            // Skip to a phase.
            var phases = new[] { "Main 1", "Battle", "Main 2", "End" };
            for (int i = 0; i < phases.Length; i++)
            {
                var phase = (Phase)(i + 2);   // the list starts at Main 1 (Draw and Standby run by themselves)
                Small(panel, phases[i], 14 + (i % 3) * 98, 230 + (i / 3) * 42, 94, () => duel.SendLive(e => e.DebugSkipToPhase(phase)));
            }

            Small(panel, "Print engine state", 14, 330, 290, () => Debug.Log(duel.LiveEngine.DebugDescribe()));

            CycleCard(0);
            lifeInput.text = "1000";
            panel.gameObject.SetActive(false);
        }

        // The cards you can add: the built cards of the deck files (the cards that are in the game), nothing else.
        // (Built on first use, not as a field initializer: loading assets is not allowed while Unity constructs the component.)
        private static System.Collections.Generic.List<string> builtCodes;
        private static System.Collections.Generic.List<string> BuiltCodes =>
            builtCodes ?? (builtCodes = CardFactory.BuiltCards().Select(c => c.Code).ToList());

        // A fresh engine card each time: the engine tracks every copy on its own.
        private static Card NewCard(int index) => CardFactory.FromCode(BuiltCodes[index]);

        private void CycleCard(int step)
        {
            cardIndex = (cardIndex + step + BuiltCodes.Count) % BuiltCodes.Count;
            cardName.text = CardDatabase.Find(BuiltCodes[cardIndex]).name;
        }

        // The number in the LP field (0 when it is empty).
        private int Life() => int.TryParse(lifeInput.text, out int value) ? Mathf.Max(0, value) : 0;

        private void ChangeLife(int step) => lifeInput.text = Mathf.Max(0, Life() + step).ToString();

        private static void Small(RectTransform parent, string label, float x, float y, float w, UnityEngine.Events.UnityAction onClick)
        {
            var button = Ui.Button(parent, "Debug_" + label, label, ButtonStyle.Secondary, onClick, 16);
            ((RectTransform)button.transform).At(x, y, w, 36);
        }
    }
}
#endif
