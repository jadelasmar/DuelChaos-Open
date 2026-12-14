#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Profiling;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // An idle duel (effects and tilt on, nothing moving) makes no per-frame garbage of its own. Measured with the Profiler's "GC Allocated In Frame",
    // against the bare menu of the SAME session: the Editor loop makes a floor of its own (about 300 B per frame in batchmode, about 10 KB in an open
    // Editor with its windows), and it is the same on the menu, so only the excess of the duel counts. The limits are far below the 10 KB per frame that was once reported and far above the Editor's noise (about 1 KB).
    public class IdleGcPlayTests
    {
        private const float LimitExtraBytesPerFrame = 3072;
        // The shown overlay writes its text (strings and a TMP mesh) twice a second on purpose: dev builds only, so it only has to stay small, not nothing.
        private const float LimitOverlayExtraBytesPerFrame = 6144;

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
            account?.Dispose();
            account = null;
        }

        private TempDecks account;

        private static IEnumerator Load(DuelMode? mode)
        {
            DuelController.SeedOverride = 1;
            DuelController.StartMode = mode;
            DuelController.EffectsEnabled = true;
            DuelController.SkipOpeningDeal = true;
            DuelController.StandbySeconds = 0;
            DuelController.PhaseWindowsEnabled = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Duel1v1.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
            for (int i = 0; i < 120; i++) yield return null;   // the opening settles
        }

        // The lowest average of three windows: the Editor's own work moves a window by about a kilobyte, a leak of the game is in every window.
        private static IEnumerator Measure(System.Action<float, long> done)
        {
            const int frames = 60, windows = 3;
            float best = float.MaxValue; long worst = 0;
            using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                yield return null;
                for (int w = 0; w < windows; w++)
                {
                    long sum = 0;
                    for (int i = 0; i < frames; i++)
                    {
                        yield return null;
                        sum += recorder.LastValue;
                        if (recorder.LastValue > worst) worst = recorder.LastValue;
                    }
                    best = System.Math.Min(best, sum / (float)frames);
                }
            }
            done(best, worst);
        }

        private static IEnumerator Average(string what, System.Action<float> done)
        {
            float average = 0; long worst = 0;
            yield return Measure((a, w) => { average = a; worst = w; });
            Debug.Log($"IDLEGC {what}: {average:0} B/frame average, {worst} worst frame");
            done(average);
        }

        [UnityTest]
        public IEnumerator TheIdleDuelMakesNoPerFrameGarbage()
        {
            float menu = 0, duel = 0, shown = 0;
            account = TempDecks.WithStarterDecks();   // (sign-in only: the menu is behind the sign-in, and a Normal duel takes its decks from the account)
            yield return Load(null);
            yield return Average("menu only", v => menu = v);
            DuelController.PendingSetup = account.Setup(0, 1);
            yield return Load(DuelMode.Normal);
            yield return Average("duel, overlay hidden", v => duel = v);
            var panel = Resources.FindObjectsOfTypeAll<RectTransform>().FirstOrDefault(t => t.name == "DevStats" && t.gameObject.scene.IsValid());
            Assert.IsNotNull(panel, "the overlay panel exists");
            panel.gameObject.SetActive(true);
            for (int i = 0; i < 60; i++) yield return null;   // the first show builds the text mesh once
            yield return Average("duel, overlay shown", v => shown = v);
            Assert.Less(duel - menu, LimitExtraBytesPerFrame, $"the idle duel's managed bytes per frame over the menu's ({menu:0})");
            Assert.Less(shown - menu, LimitOverlayExtraBytesPerFrame, $"with the overlay shown, over the menu's ({menu:0})");
        }
    }
}
#endif
