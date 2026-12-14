#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DuelChaos.View.PlayTests
{
    // A real duel scene, a Fusion Summon with Merge from the first click to the board after it, desktop and phone shape. The duel is the Ground starter deck
    // with a Fusion Deck of both sample Fusion Monsters (Merged Knight, Merged Drake). What is driven through the real screen: the click on the EXTRA tile, the
    // Fusion tab, the card menu of Merge and its "Activate" button, the questions (drawer, bar, dialog). The answers go to the engine through the same calls the
    // Confirm button makes.
    // The walk is shared: FusionPlayTests runs it, FusionPlayScreenshots (Explicit) runs it and saves the screen at each step.
    public abstract class FusionPlayBase
    {
        private const string Scene = "Assets/Scenes/Duel1v1.unity";
        private TempDecks account;

        [SetUp]
        public void SetUp()
        {
            DuelController.SeedOverride = 1;
            DuelController.StartMode = DuelMode.Normal;
            DuelController.EffectsEnabled = false;
            DuelController.SkipOpeningDeal = true;
            DuelController.StandbySeconds = 0;
            DuelController.PhaseWindowsEnabled = false;
            NetSession.MenuMessage = null;
            // The Ground cards plus both Fusion Monsters, in a deck folder of its own (never the player's).
            var ground = CardFactory.StarterDecks()[0];
            var saved = new SavedDeck { name = "Fusion test", main = new System.Collections.Generic.List<string>(ground.main),
                                        extra = new System.Collections.Generic.List<string> { "F01", "F02" } };
            account = new TempDecks(new[] { saved });
            DuelController.PendingSetup = account.Setup(0, 0);
        }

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
            ScreenMetrics.CompactOverride = null;
            account?.Dispose();
            NetSession.MenuMessage = null;
        }

        private static GameObject Find(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Select(t => t.gameObject).FirstOrDefault(g => g.name == name);

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        // The screen fades one question out before it shows the next one: wait until the named piece of the screen is there.
        private static IEnumerator WaitFor(string name)
        {
            float end = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < end && Find(name) == null) yield return null;
            yield return Frames(3);   // (it comes in with a short slide)
        }

        private static void Place(DuelEngine engine, Card card, Seat seat, Zone zone) => engine.DebugPlace(card, seat, zone);

        // The whole walk. `shot` is told the name of a step ("fusion-deck", ...) when the screen shows it; the plain test ignores it.
        protected static IEnumerator Walk(bool compact, System.Func<string, IEnumerator> shot)
        {
            ScreenMetrics.CompactOverride = compact;
            string tag = compact ? "compact" : "desktop";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return Frames(2);
            var controller = Object.FindFirstObjectByType<DuelController>();
            var engine = controller.LiveEngine;
            Assert.IsNotNull(engine);
            yield return Frames(3);
            var seat = controller.Viewer;
            Assert.AreSame(seat, engine.ActiveSeat);
            Assert.AreEqual(compact, HudView.Compact);

            // 1. the EXTRA tile of my side: a click opens the Fusion tab with my Fusion Deck
            int extra = seat.ExtraDeck.Count;
            Assert.Greater(extra, 0, "the deck has an Extra Deck");
            var tile = Find("Slot_MyFusion0");
            Assert.IsNotNull(tile, "the EXTRA tile");
            tile.GetComponent<Clickable>().Clicked();
            yield return Frames(3);
            Assert.IsNotNull(Find("PileOverlay"), "the pile browser is open");
            Assert.IsNotNull(Find("PileTab_Fusion"), "the Fusion tab");
            Assert.AreEqual(extra, Find("PileContent").transform.childCount, "every card of the Fusion Deck, face-up");
            yield return shot($"live-fusion-deck-{tag}.png");
            Find("PileClose").GetComponent<Button>().onClick.Invoke();
            yield return Frames(2);
            Assert.IsNull(Find("PileOverlay"), "Close closes it");

            // the opponent's EXTRA tile does not open anything
            Find("Slot_FoeFusion0").GetComponent<Clickable>().Clicked();
            yield return Frames(2);
            Assert.IsNull(Find("PileOverlay"), "a Fusion Deck of the opponent is secret");

            // 2. Merge and the two materials of Merged Knight in the hand: the card menu offers Activate
            var merge = CardFactory.FromCode("S08");
            var warrior = CardFactory.FromCode("N04");
            var pyro = CardFactory.FromCode("N05");
            Place(engine, merge, seat, Zone.Hand);
            Place(engine, warrior, seat, Zone.Hand);
            Place(engine, pyro, seat, Zone.Hand);
            yield return Frames(3);
            var action = controller.ActionsFor(merge).Single(a => a.Label == "Activate");
            Assert.IsNull(action.WhyNot, action.WhyNot);
            action.Run();
            yield return Frames(4);

            // 3. the questions
            Assert.AreEqual(PromptType.ChooseCards, engine.PendingPrompt.Type);
            yield return WaitFor("PromptDrawer");
            var knight = engine.PendingPrompt.Cards.First(c => c.Name == "Merged Knight");
            Assert.IsNotNull(Find("PromptDrawer"), "the Fusion Monsters of my Fusion Deck: the drawer");
            yield return shot($"live-fusion-pick-{tag}.png");
            engine.AnswerCards(new[] { engine.PendingPrompt.Cards.ToList().IndexOf(knight) });
            yield return WaitFor("PromptBar");
            Assert.IsNotNull(Find("PromptBar"), "the materials lie on the board: the bar");
            yield return shot($"live-fusion-material-{tag}.png");
            engine.AnswerCards(new[] { engine.PendingPrompt.Cards.ToList().IndexOf(warrior) });
            yield return Frames(3);
            engine.AnswerCards(new[] { engine.PendingPrompt.Cards.ToList().IndexOf(pyro) });
            yield return WaitFor("PromptDialog");
            Assert.IsNotNull(Find("PromptDialog"), "Attack or Defense Position");
            yield return shot($"live-fusion-position-{tag}.png");
            engine.AnswerOption(0);
            float end = Time.realtimeSinceStartup + 4f;   // the screen plays the summon (the effects are off: a short wait is enough)
            while (Time.realtimeSinceStartup < end) yield return null;

            Assert.AreEqual(Zone.MonsterZone, knight.Zone);
            Assert.AreEqual(Zone.Graveyard, warrior.Zone);
            Assert.AreEqual(Zone.Graveyard, pyro.Zone);
            Assert.AreEqual(Zone.Graveyard, merge.Zone);
            Assert.AreEqual(extra - 1, seat.ExtraDeck.Count);
            yield return shot($"live-fusion-done-{tag}.png");
        }
    }
}
#endif
