#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DuelChaos.Engine;
using DuelChaos.Tests.Support;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DuelChaos.View.PlayTests
{
    // The hidden-information cards (built in code: HiddenInfoCards) in the real duel scene. Two walks share this base: one screen (it follows the acting seat) and a LAN machine (the screen is fixed to
    // its own seat: only the looker's machine ever opens the look; here the other machine is the viewer).
    // The engine is driven for the turn changes, the dialogs are clicked like a player does. FusionPlayBase's helpers are repeated on purpose: the two walks
    // are different tests of different rules.
    public abstract class LookPlayBase
    {
        private const string Scene = "Assets/Scenes/Duel1v1.unity";

        [SetUp]
        public void SetUp()
        {
            DuelController.SeedOverride = 3;
            DuelController.StartMode = DuelMode.Normal;
            DuelController.EffectsEnabled = false;
            DuelController.SkipOpeningDeal = true;
            DuelController.StandbySeconds = 0;
            DuelController.PhaseWindowsEnabled = false;
            NetSession.MenuMessage = null;
            account = TempDecks.WithStarterDecks();
            DuelController.PendingSetup = account.Setup(0, 0);   // the same starter deck on both sides
        }

        private TempDecks account;

        [TearDown]
        public void TearDown()
        {
            DuelController.SeedOverride = null;
            DuelController.StartMode = null;
            DuelController.EffectsEnabled = true;
            DuelController.SkipOpeningDeal = false;
            DuelController.StandbySeconds = 0.5f;
            DuelController.PhaseWindowsEnabled = true;
            DuelController.PendingSetup = null;
            DuelController.LocalTurnIndex = -1;
            ScreenMetrics.CompactOverride = null;
            NetSession.MenuMessage = null;
            account?.Dispose();
        }

        protected static GameObject Find(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Select(t => t.gameObject).FirstOrDefault(g => g.name == name);

        protected static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        protected static IEnumerator WaitFor(string name, float seconds = 4f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end && Find(name) == null) yield return null;
            yield return Frames(3);
        }

        protected static IEnumerator WaitUntilGone(string name, float seconds = 4f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end && Find(name) != null) yield return null;
            yield return Frames(3);
        }

        protected static void Click(string name) => Find(name).GetComponent<Button>().onClick.Invoke();

        // The pictures of the opponent's hand (the fan along the top edge): how many show a face.
        protected static int FacesInFoeHand() =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(t => t.name == "FoeHand")
                .SelectMany(t => t.GetComponentsInChildren<CardView>(false)).Count(v => v.FaceUp && v.Card != null);

        // A look card on the screen anywhere (the dialog's picture), face-up.
        protected static bool LookCardShown() => Find("LookCard") != null;

        protected DuelController Controller;

        protected IEnumerator Boot(bool compact, int localTurnIndex)
        {
            ScreenMetrics.CompactOverride = compact;
            DuelController.LocalTurnIndex = localTurnIndex;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return Frames(2);
            Controller = Object.FindFirstObjectByType<DuelController>();
            Assert.IsNotNull(Controller.LiveEngine);
            yield return Frames(3);
        }

        // Ends the turn of the engine; the hand limit of a long hand is answered by discarding the first cards.
        protected static void EndTurn(DuelEngine engine)
        {
            engine.EndTurn();
            while (engine.PendingPrompt != null && engine.PendingPrompt.Text.StartsWith("Hand limit"))
                engine.AnswerCards(Enumerable.Range(0, engine.PendingPrompt.Min).ToArray());
        }

        // ---- the one-screen walk: a reveal monster shows the hands, a hand look shows one card to its player only, then the screen follows the opponent's turn ----

        protected IEnumerator WalkOneScreen(bool compact, System.Func<string, IEnumerator> shot)
        {
            string tag = compact ? "compact" : "desktop";
            yield return Boot(compact, -1);
            var engine = Controller.LiveEngine;
            var me = engine.TurnOrder[0];
            var foe = engine.TurnOrder[1];
            Assert.AreSame(me, Controller.Viewer);
            Assert.AreEqual(compact, HudView.Compact);

            // 1. a face-up reveal monster: the opponent's hand is drawn face-up on my screen
            var reveal = HiddenInfoCards.MutualReveal();
            engine.DebugPlace(reveal, me, Zone.Hand);
            yield return Frames(3);
            Assert.AreEqual(0, FacesInFoeHand(), "before the reveal the opponent's hand shows only backs");
            Controller.ActionsFor(reveal).First(a => a.Label == "Summon").Run();
            yield return Frames(8);
            Assert.AreEqual(foe.Hand.Count, FacesInFoeHand(), "every card of their hand shows its face");
            yield return shot($"live-look-reveal-{tag}.png");
            engine.DebugDestroy(reveal);
            yield return Frames(4);
            Assert.AreEqual(0, FacesInFoeHand(), "the reveal is gone: backs again");

            // 2. a private look at one card of the opponent's hand
            var look = HiddenInfoCards.HandLook();
            engine.DebugPlace(look, me, Zone.Hand);
            yield return Frames(3);
            Controller.ActionsFor(look).First(a => a.Label == "Activate").Run();
            yield return PassResponses(engine);
            yield return WaitFor("LookCard");
            Assert.IsTrue(engine.PendingPrompt.IsLook);
            Assert.AreSame(me, engine.PendingPrompt.Seat);
            var shown = Find("LookCard").GetComponentInChildren<CardView>();
            Assert.IsTrue(shown.FaceUp, "the looker sees the face");
            CollectionAssert.Contains(foe.Hand, shown.Card, "a card of the opponent's hand");
            yield return shot($"live-look-card-{tag}.png");

            Click("OKButton");
            yield return WaitUntilGone("LookCard");
            EndTurn(engine);
            yield return Frames(30);   // the opponent's turn: the screen follows it
            Assert.IsFalse(LookCardShown(), "the look is gone from the screen");
            Assert.AreSame(foe, Controller.Viewer);
            yield return shot($"live-look-handover-{tag}.png");
            Assert.IsNull(Find("PromptDialog"), "the opponent is not asked anything and sees no dialog");
        }

        // The opponent lets the activation resolve (a chain answer is a pass).
        protected static IEnumerator PassResponses(DuelEngine engine)
        {
            for (int i = 0; i < 10 && engine.PendingPrompt != null && engine.PendingPrompt.IsResponse; i++)
            {
                engine.Pass();
                yield return Frames(2);
            }
            yield return Frames(4);
        }

        // ---- the LAN walk: this machine sits at one seat; the look is for seat 0 ----

        protected IEnumerator WalkLan(bool looksHere, bool compact, System.Func<string, IEnumerator> shot)
        {
            string tag = (looksHere ? "looker" : "other") + "-" + (compact ? "compact" : "desktop");
            yield return Boot(compact, looksHere ? 0 : 1);
            var engine = Controller.LiveEngine;
            var me = engine.TurnOrder[0];
            var foe = engine.TurnOrder[1];
            Assert.AreSame(looksHere ? me : foe, Controller.Viewer, "a LAN screen is fixed to its own seat");

            var look = HiddenInfoCards.HandLook();
            engine.DebugPlace(look, me, Zone.Hand);
            engine.Activate(look);
            yield return PassResponses(engine);
            yield return looksHere ? WaitFor("LookCard") : Frames(30);   // (on the other machine nothing may ever open)
            Assert.IsTrue(engine.PendingPrompt.IsLook);
            Assert.AreSame(me, engine.PendingPrompt.Seat);
            Assert.AreEqual(looksHere, LookCardShown(), looksHere ? "the look opens on the looker's machine" : "the look never opens on the other machine");
            Assert.AreEqual(0, FacesInFoeHand(), "no hand is shown");
            yield return shot($"live-lan-look-{tag}.png");

            if (looksHere) Click("OKButton"); else engine.AnswerOption(0);
            Assert.IsNull(engine.PendingPrompt);
            yield return WaitUntilGone("LookCard");
            Assert.IsFalse(LookCardShown(), "OK closes the look");
        }
    }
}
#endif
