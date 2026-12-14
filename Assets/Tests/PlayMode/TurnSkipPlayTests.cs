#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // A skipped turn (Gamble) sends a TurnSkippedMessage that has no NewTurnMessage of its own. The screen of every machine of a LAN game and the hot-seat screen get the same engine
    // messages from their own engine (the LAN carries only the players' actions), so one real duel scene covers both: the message is handled, banner and log line included, nothing throws.
    public class TurnSkipPlayTests
    {
        private const string Scene = "Assets/Scenes/Duel1v1.unity";

        [SetUp]
        public void SetUp()
        {
            DuelController.SeedOverride = 1;
            DuelController.StartMode = DuelMode.Normal;
            DuelController.EffectsEnabled = true;   // the banner is part of what is checked
            DuelController.SkipOpeningDeal = true;
            DuelController.StandbySeconds = 0;
            DuelController.PhaseWindowsEnabled = false;
            NetSession.MenuMessage = null;
            account = TempDecks.WithStarterDecks();   // (a Normal duel has no deck of its own: sign-in only, decks from the server)
            DuelController.PendingSetup = account.Setup(0, 1);
        }

        private TempDecks account;

        [TearDown]
        public void TearDown()
        {
            account?.Dispose();
            account = null;
            DuelController.SeedOverride = null;
            DuelController.StartMode = null;
            DuelController.EffectsEnabled = true;
            DuelController.SkipOpeningDeal = false;
            DuelController.StandbySeconds = 0.5f;
            DuelController.PhaseWindowsEnabled = true;
            DuelController.PendingSetup = null;
            NetSession.MenuMessage = null;
        }

        private static IEnumerator EndTurn(DuelEngine engine)
        {
            engine.EndTurn();
            for (int i = 0; i < 60 && engine.PendingPrompt != null; i++)
            {
                var prompt = engine.PendingPrompt;
                if (prompt.Text.StartsWith("Hand limit")) engine.AnswerCards(Enumerable.Range(0, prompt.Min).ToArray());
                else break;
                yield return null;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ASkippedTurnIsShownAndTheDuelGoesOnToTheNextPlayer()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            var controller = Object.FindFirstObjectByType<DuelController>();
            var engine = controller.LiveEngine;
            Assert.IsNotNull(engine);
            yield return null;
            var skipper = engine.TurnOrder[0];
            engine.DebugSkipNextTurn(skipper);

            yield return EndTurn(engine);   // turn 2: the opponent
            yield return EndTurn(engine);   // turn 3 is skipped
            float end = Time.realtimeSinceStartup + 12f;   // the screen plays its messages one after the other (the banners take their time)
            while (Time.realtimeSinceStartup < end && !ScreenShows("skips turn 3")) yield return null;

            Assert.AreEqual(4, engine.TurnNumber, "the skipped turn still counts");
            Assert.AreNotSame(skipper, engine.ActiveSeat);
            Assert.IsTrue(engine.Log.OfType<TurnSkippedMessage>().Any(m => m.TurnNumber == 3 && m.Seat == skipper));
            Assert.IsTrue(ScreenShows("skips turn 3"), "the log line of the screen");
        }

        private static bool ScreenShows(string text) =>
            Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(t => t.text != null && t.text.Contains(text));
    }
}
#endif
