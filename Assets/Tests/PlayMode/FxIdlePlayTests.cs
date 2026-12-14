#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // Probe for "an effect streak shows although effects are off" (seen in the test-lab screenshots of Stop 8): a duel that has only just started, with effects off, must hold no running effect.
    public class FxIdlePlayTests
    {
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
            DuelController.PendingSetup = null;
            account?.Dispose();
            account = null;
        }

        // A Normal duel has no deck of its own (sign-in only, decks from the server): a fake account hands it two.
        private TempDecks account;
        private void SignInWithDecks()
        {
            account = TempDecks.WithStarterDecks();
            DuelController.PendingSetup = account.Setup(0, 1);
        }

        [UnityTest]
        public IEnumerator ADuelWithEffectsOff_RunsNoEffect([Values(DuelMode.Normal, DuelMode.Test)] DuelMode mode)
        {
            if (mode == DuelMode.Normal) SignInWithDecks();
            DuelController.SeedOverride = 1;
            DuelController.StartMode = mode;
            DuelController.EffectsEnabled = false;
            DuelController.SkipOpeningDeal = true;
            DuelController.StandbySeconds = 0;
            DuelController.PhaseWindowsEnabled = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Duel1v1.unity", new LoadSceneParameters(LoadSceneMode.Single));
            float end = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < end) yield return null;

            var controller = Object.FindFirstObjectByType<DuelController>();
            var fx = (object)typeof(DuelController).GetField("fx", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);
            var live = (System.Collections.IEnumerable)typeof(FxView).GetField("live", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(fx);
            var names = new List<string>();
            foreach (var item in live) names.Add(item.GetType().Name);
            Assert.IsEmpty(names, mode + ": running effects after 3 s with effects off: " + string.Join(", ", names));
        }


        // ---- unparked (Part 3) ----
        // One screen (Normal mode): after the first player's Equip Spell has its monster picked, the OTHER player's answer window must reach the screen (the screen follows that seat).
        [UnityTest]
        public IEnumerator TheOpponentsAnswerWindowReachesTheScreen()
        {
            SignInWithDecks();
            DuelController.SeedOverride = 1;
            DuelController.StartMode = DuelMode.Normal;
            DuelController.EffectsEnabled = false;
            DuelController.SkipOpeningDeal = true;
            DuelController.StandbySeconds = 0;
            DuelController.PhaseWindowsEnabled = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Duel1v1.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
            var controller = Object.FindFirstObjectByType<DuelController>();
            var engine = controller.LiveEngine;
            var seat = controller.Viewer;
            var sword = CardFactory.FromCode("S06"); var mirror = CardFactory.FromCode("T04");   // Plain Blade; the foe's Spell Block answers a Spell
            var mine = CardFactory.FromCode("N04"); var foe = CardFactory.FromCode("N05");
            engine.DebugPlace(sword, seat, Zone.Hand);
            engine.DebugPlace(mine, seat, Zone.MonsterZone);
            engine.DebugPlace(foe, engine.Teams[1].Seats[0], Zone.MonsterZone);
            engine.DebugPlace(mirror, engine.Teams[1].Seats[0], Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(CardFactory.FromCode("N01"), engine.Teams[1].Seats[0], Zone.Hand);   // (Spell Block's cost: a card to discard)
            yield return null; yield return null;
            controller.ActionsFor(sword).Single(a => a.Label == "Activate").Run();
            yield return null; yield return null;
            engine.AnswerCards(new[] { engine.PendingPrompt.Cards.ToList().IndexOf(mine) });
            float end = Time.realtimeSinceStartup + 6f;
            bool shown = false;
            while (Time.realtimeSinceStartup < end && !shown)
            {
                yield return null;
                var texts = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None).Select(t => t.text ?? "").ToList();
                shown = texts.Any(t => t.Contains("Chain: respond?"));
            }
            var animating = (bool)typeof(DuelController).GetField("animating", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);
            var inbox = (System.Collections.ICollection)typeof(DuelController).GetField("inbox", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);
            Assert.IsTrue(shown, $"pending: {engine.PendingPrompt?.Text} (response {engine.PendingPrompt?.IsResponse}, seat {engine.PendingPrompt?.Seat?.Label}); viewer {controller.Viewer.Label}; animating {animating}; inbox {inbox.Count}");
        }

    }
}
#endif
