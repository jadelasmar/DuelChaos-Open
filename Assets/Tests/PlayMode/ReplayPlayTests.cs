#if UNITY_EDITOR
using System.Collections;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // Watching a replay in the real duel scene: a duel of the fake account's real decks is recorded by seeded random play on the engine, saved, and played
    // back by the duel screen. The screen must run the recorded commands by itself, show every hand face-up, open no question, let nobody play a card, and the control bar must work.
    // The Explicit screenshots go to Docs/screenshots/replays/.
    public class ReplayPlayTests : ReplayPlayBase
    {
        [UnityTest]
        public IEnumerator A_replay_runs_by_itself_shows_every_hand_opens_no_question_and_cannot_be_played()
        {
            ReplayLog log;
            using (var account = TempDecks.WithStarterDecks())
                log = RecordDuel(account, 21, 160);
            Assert.Greater(log.Commands.Count, 20, "the random play did something");
            DuelController.PhaseWindowsEnabled = log.PhaseWindows;
            using (var account = TempDecks.WithStarterDecks())
            {
                yield return BootReplay(log, false);
                Assert.IsTrue(Controller.IsReplay);
                Assert.IsTrue(HudView.ReplayBar);
                Assert.IsNotNull(Find("ReplayBar"), "the control bar is on the screen");
                Assert.AreSame(Controller.LiveEngine.TurnOrder[0], Controller.Viewer, "a replay stays on the first seat");

                yield return WaitForPosition(Controller, 6);
                Assert.GreaterOrEqual(Controller.ReplayPosition, 6, "the replay runs the recorded actions by itself");
                Assert.Greater(FacesInFoeHand(), 0, "the opponent's hand is shown face-up");

                // nobody plays a card: a call from the screen does nothing
                var me = Controller.LiveEngine.TurnOrder[0];
                int handBefore = me.Hand.Count;
                Controller.Send(e => e.EndTurn());
                Assert.AreEqual(handBefore, me.Hand.Count);
                bool over = Controller.LiveEngine.IsOver;
                Controller.Send(e => e.Surrender(Controller.LiveEngine.Teams[0]));
                Assert.AreEqual(over, Controller.LiveEngine.IsOver, "a surrender from the screen is ignored");

                // Pause stops it, Step moves one action, Play goes on
                Controller.ReplayTogglePlay();
                yield return Frames(30);
                int paused = Controller.ReplayPosition;
                yield return new WaitForSeconds(1.5f);
                Assert.AreEqual(paused, Controller.ReplayPosition, "paused: nothing runs");
                Controller.ReplayStep();
                yield return WaitForPosition(Controller, paused + 1, 20f);
                Assert.Greater(Controller.ReplayPosition, paused, "one step runs the next action");
                int afterStep = Controller.ReplayPosition;
                yield return new WaitForSeconds(1.5f);
                Assert.AreEqual(afterStep, Controller.ReplayPosition, "and it stays paused after a step");
                Controller.ReplayCycleSpeed();
                Controller.ReplayTogglePlay();
                yield return WaitForPosition(Controller, log.Commands.Count, 120f);
                Assert.IsTrue(Controller.ReplayEnded, "it plays to the end");
                Assert.IsTrue(Controller.LiveEngine.IsOver);
                Assert.AreEqual(log.Winner, Controller.LiveEngine.Winner.Index, "the same winner as the duel that was recorded");
            }
        }
    }
}
#endif
