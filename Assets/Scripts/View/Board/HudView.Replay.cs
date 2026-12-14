using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The controls of a replay: a row in the left column, between the card viewer and your life points, that exists only while a replay
    // plays (the viewer is that much shorter). A thin line shows how far the replay has come, under five buttons of 48 units or more: Play / Pause, Step (to the next
    // action), the speed (x1, x2, x4), Restart and Exit. The buttons only call the duel screen, which owns the replay (DuelController.Replay.cs); this file is the look.
    public partial class HudView
    {
        public static bool ReplayBar;   // set before the screen is built: this duel is a replay

        public const float ReplayButton = 48, ReplayGap = 6, ReplayLine = 6;
        public static float ReplayBarHeight => ReplayLine + ReplayGap + ReplayButton;

        public Button ReplayPlayButton, ReplayStepButton, ReplaySpeedButton, ReplayRestartButton, ReplayExitButton;
        private Image replayPlayIcon, replayFill;
        private TextMeshProUGUI replaySpeedLabel;

        private void BuildReplayBar(RectTransform left, float x, float y, float width)
        {
            var bar = Ui.Rect(left, "ReplayBar").At(x, y, width, ReplayBarHeight);
            var track = Ui.Image(bar, "ProgressTrack", Theme.line, UiSprites.Solid(3));
            track.type = Image.Type.Sliced; track.raycastTarget = false;
            track.rectTransform.At(0, 0, width, ReplayLine);
            replayFill = Ui.Image(track.transform, "ProgressFill", Theme.focus, UiSprites.Solid(3));
            replayFill.type = Image.Type.Sliced; replayFill.raycastTarget = false;
            replayFill.rectTransform.anchorMin = Vector2.zero; replayFill.rectTransform.anchorMax = new Vector2(0, 1);
            replayFill.rectTransform.offsetMin = replayFill.rectTransform.offsetMax = Vector2.zero;

            float buttonW = (width - 4 * ReplayGap) / 5f, top = ReplayLine + ReplayGap;
            ReplayPlayButton = ReplayIconButton(bar, "ReplayPlay", MenuIcon.Pause, 0, buttonW, top, out replayPlayIcon);
            ReplayStepButton = ReplayIconButton(bar, "ReplayStep", MenuIcon.Step, 1, buttonW, top, out _);
            ReplaySpeedButton = Ui.Button(bar, "ReplaySpeed", "x1", ButtonStyle.Neutral, null, 18);
            ((RectTransform)ReplaySpeedButton.transform).At(2 * (buttonW + ReplayGap), top, buttonW, ReplayButton);
            replaySpeedLabel = ReplaySpeedButton.GetComponentInChildren<TextMeshProUGUI>();
            ReplayRestartButton = ReplayIconButton(bar, "ReplayRestart", MenuIcon.Restart, 3, buttonW, top, out _);
            ReplayExitButton = ReplayIconButton(bar, "ReplayExit", MenuIcon.Close, 4, buttonW, top, out _);
            ReplayExitButton.AsCancel();
        }

        private Button ReplayIconButton(RectTransform bar, string name, MenuIcon icon, int column, float buttonW, float top, out Image image)
        {
            var button = Ui.Button(bar, name, "", ButtonStyle.Neutral, null, 18);
            ((RectTransform)button.transform).At(column * (buttonW + ReplayGap), top, buttonW, ReplayButton);
            button.GetComponentInChildren<TextMeshProUGUI>().gameObject.SetActive(false);
            image = Ui.Image(button.transform, "Icon", Theme.text, MenuSprites.Icon(icon));
            image.raycastTarget = false; image.preserveAspect = true;
            var rt = image.rectTransform;
            rt.anchorMin = new Vector2(0.22f, 0.2f); rt.anchorMax = new Vector2(0.78f, 0.8f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return button;
        }

        // The replay moved on or a button changed it: the icon of the first button (Pause while it plays, Play while it waits), the speed and how far it has come.
        public void SetReplay(bool playing, int speed, float progress)
        {
            if (replayPlayIcon == null) return;
            replayPlayIcon.sprite = MenuSprites.Icon(playing ? MenuIcon.Pause : MenuIcon.Play);
            replaySpeedLabel.text = "x" + speed;
            var fill = replayFill.rectTransform;
            fill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1);
        }
    }
}
