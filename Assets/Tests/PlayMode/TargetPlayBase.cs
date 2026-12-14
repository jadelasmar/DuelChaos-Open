#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DuelChaos.View.PlayTests
{
    // The live screen for a target chosen with the activation. Plain Blade (an Equip Spell) is activated from the hand: the first question is the monster it designates (the board pick),
    // then the opponent's Set Spell Block gets its answer window, pays its cost and negates the Blade. Driven through the real scene, desktop and phone shape; the answers go to the engine
    // through the same calls the Confirm button makes. TargetPlayTests runs the walk, TargetPlayScreenshots (Explicit) saves the screen at each step.
    public abstract class TargetPlayBase
    {
        private const string Scene = "Assets/Scenes/Duel1v1.unity";

        [SetUp]
        public void SetUp()
        {
            DuelController.SeedOverride = 1;
            DuelController.StartMode = DuelMode.Test;   // the test lab: the screen follows whoever must answer (hot-seat would cover it with a hand-over screen)
            DuelController.EffectsEnabled = false;
            DuelController.SkipOpeningDeal = true;
            DuelController.StandbySeconds = 0;
            DuelController.PhaseWindowsEnabled = false;
            NetSession.MenuMessage = null;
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
            ScreenMetrics.CompactOverride = null;
            NetSession.MenuMessage = null;
        }

        private static GameObject Find(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Select(t => t.gameObject).FirstOrDefault(g => g.name == name);

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        // The bar fades one question out before it shows the next: wait until the screen shows the text of the question the engine is asking now.
        private static IEnumerator WaitForQuestion(DuelEngine engine, string shows = null)
        {
            string text = shows ?? engine.PendingPrompt.Text;   // an answer window is a dialog of its own: "Chain: respond?"
            float end = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < end && !Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None).Any(t => t.text != null && t.text.Contains(text))) yield return null;
            yield return Frames(6);
            Assert.IsTrue(Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None).Any(t => t.text != null && t.text.Contains(text)), "the screen shows: " + text + " | on screen: " + string.Join(" / ", Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None).Where(t => t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text)).Select(t => t.text)));
        }

        private static void Answer(DuelEngine engine, Card card) => engine.AnswerCards(new[] { engine.PendingPrompt.Cards.ToList().IndexOf(card) });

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
            var foeSeat = engine.Teams[1].Seats[0];
            Assert.AreSame(seat, engine.ActiveSeat);
            Assert.AreEqual(compact, HudView.Compact);

            var sword = CardFactory.FromCode("S06");      // Plain Blade: an Equip Spell
            var mirror = CardFactory.FromCode("T04");     // Spell Block: discard 1 card to negate a Spell
            var mine = CardFactory.FromCode("N04");
            var foe = CardFactory.FromCode("N05");
            var cost = CardFactory.FromCode("N01");
            engine.DebugPlace(sword, seat, Zone.Hand);
            engine.DebugPlace(mine, seat, Zone.MonsterZone);
            engine.DebugPlace(foe, foeSeat, Zone.MonsterZone);
            engine.DebugPlace(mirror, foeSeat, Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(cost, foeSeat, Zone.Hand);
            yield return Frames(4);

            // 1. Activate: the first question is the monster the Spell designates (a board pick), before any answer window
            var activate = controller.ActionsFor(sword).Single(a => a.Label == "Activate");
            Assert.IsNull(activate.WhyNot, activate.WhyNot);
            activate.Run();
            yield return Frames(4);
            Assert.IsNotNull(engine.PendingPrompt);
            Assert.IsFalse(engine.PendingPrompt.IsResponse, "the target is asked first");
            CollectionAssert.AreEquivalent(new[] { mine, foe }, engine.PendingPrompt.Cards);
            yield return WaitForQuestion(engine);
            Assert.IsNotNull(Find("PromptBar"), "the monsters lie on the board: the bar");
            yield return shot($"live-target-pick-{tag}.png");
            Answer(engine, mine);
            yield return Frames(4);

            // 2. the opponent's answer window: Spell Block is offered
            Assert.IsTrue(engine.PendingPrompt.IsResponse, "the answer window of the opponent");
            CollectionAssert.Contains(engine.PendingPrompt.Cards, mirror);
            yield return WaitForQuestion(engine, "Chain: respond?");
            yield return shot($"live-target-answer-{tag}.png");
            Answer(engine, mirror);
            yield return Frames(4);

            // 3. Spell Block's controller picks the card to discard (the cost)
            Assert.IsFalse(engine.PendingPrompt.IsResponse);
            CollectionAssert.AreEquivalent(new[] { cost }, engine.PendingPrompt.Cards, "the one card in the opponent's hand");
            yield return WaitForQuestion(engine);
            yield return shot($"live-target-cost-{tag}.png");
            Answer(engine, cost);
            float end = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < end && engine.PendingPrompt != null) { if (engine.PendingPrompt.IsResponse) engine.Pass(); yield return null; }

            Assert.AreEqual(0, mine.EquipCards.Count, "the Blade was negated");
            Assert.AreEqual(Zone.Graveyard, sword.Zone);
            Assert.AreEqual(Zone.Graveyard, cost.Zone);
            yield return shot($"live-target-done-{tag}.png");
        }
    }
}
#endif
