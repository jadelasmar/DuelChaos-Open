using System;
using DuelChaos.Engine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DuelChaos.View
{
    // Watching a replay: the duel is built exactly as it was played (same decks, same seed, same phase windows), but nobody plays it. The recorded
    // commands are run one after the other on the engine as soon as the screen has caught up with the last one, and the screen plays every message as it always does. The
    // screen stays on the first seat; every hand is shown face-up and every card can be looked at; no question opens (the next command answers it); the cards cannot
    // be played. Controls (HudView.Replay.cs): Play / Pause, Step, speed, Restart, Exit.
    public partial class DuelController
    {
        public static ReplayLog PendingReplay;   // the replay the next duel plays (the Replays screen sets it together with PendingSetup); Begin takes it once

        private ReplayLog replay;
        private CardNumbers replayNumbers;
        private int replayAt;
        private bool replayPlaying = true, replayStepOnce;
        private int replaySpeed = 1;
        private float replayNextAt;
        private const float ReplayPause = 0.7f;   // between two actions at x1, before the Animation speed setting

        public bool IsReplay => replay != null;
        public int ReplayPosition => replayAt;
        public int ReplayCount => replay?.Commands.Count ?? 0;
        public bool ReplayEnded => replay != null && (replayAt >= replay.Commands.Count || (Engine != null && Engine.IsOver));

        // A question or a "pass" is minor: it is run together with the action it belongs to, so a step is one thing that happened, not one click of a window.
        private static bool IsMinor(DuelCommand c) => c.Op == "AnswerYesNo" || c.Op == "AnswerOption" || (c.Op == "AnswerCards" && c.Ids.Length == 0);

        // Called by BeginDuel right after the engine is made and before it starts (the cards are numbered before the first shuffle).
        private void PrepareReplay()
        {
            replayNumbers = new CardNumbers(LiveEngine);
            replayAt = 0; replayPlaying = true; replayStepOnce = false; replaySpeed = 1; replayNextAt = 0;
        }

        // Every frame while a replay plays, once the screen has caught up: the next action, when the pause is over and the replay is not waiting.
        private void ReplayTick()
        {
            if (Engine == null || !duelStarted || openingDeal || inbox.Count > 0 || animating || prompts.IsClosing) return;
            if (ReplayEnded) { if (replayPlaying) { replayPlaying = false; ReplayChanged(); } return; }
            if (!(replayPlaying || replayStepOnce) || Time.unscaledTime < replayNextAt) return;
            replayStepOnce = false;
            DuelCommand command;
            do
            {
                command = replay.Commands[replayAt++];
                try { command.Apply(LiveEngine, replayNumbers); }
                catch (InvalidOperationException) { }   // refused in the duel, refused again: the same on every machine
            } while (IsMinor(command) && !ReplayEnded);
            dirty = true;
            replayNextAt = Time.unscaledTime + ReplayPause * AnimationSpeed.Delay / replaySpeed;
            ReplayChanged();
        }

        private void ReplayChanged() => hud.SetReplay(replayPlaying, replaySpeed, ReplayCount == 0 ? 1f : (float)replayAt / ReplayCount);

        // ---- the buttons ----

        public void ReplayTogglePlay()
        {
            if (ReplayEnded) { ReplayRestart(); return; }   // Play at the end starts it again
            replayPlaying = !replayPlaying;
            ReplayChanged();
        }

        public void ReplayStep()
        {
            if (ReplayEnded) return;
            replayPlaying = false;
            replayStepOnce = true;
            ReplayChanged();
        }

        public void ReplayCycleSpeed()
        {
            replaySpeed = replaySpeed == 1 ? 2 : replaySpeed == 2 ? 4 : 1;
            ReplayChanged();
        }

        // A new duel screen with the same replay: the one way to a clean start (everything is built again, as for any duel).
        public void ReplayRestart()
        {
            var log = replay;
            PendingReplay = log;
            PendingSetup = ReplayStore.SetupOf(log);
            StartMode = log.Tag ? DuelMode.Tag : DuelMode.Normal;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        // Back to the Replays screen.
        public void ReplayExit()
        {
            StartScreens.Open = StartScreen.Replays;
            StartScreens.RememberForReload();
            AudioLibrary.Play(AudioEvents.SceneChange);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void WireReplayBar()
        {
            hud.ReplayPlayButton.onClick.AddListener(ReplayTogglePlay);
            hud.ReplayStepButton.onClick.AddListener(ReplayStep);
            hud.ReplaySpeedButton.onClick.AddListener(ReplayCycleSpeed);
            hud.ReplayRestartButton.onClick.AddListener(ReplayRestart);
            hud.ReplayExitButton.onClick.AddListener(ReplayExit);
            ReplayChanged();
        }
    }
}
