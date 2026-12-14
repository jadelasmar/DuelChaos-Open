#if DEVTOOLS || UNITY_EDITOR
// Dev tools: compiled into the Editor and development builds only (the build script sets DEVTOOLS). Release builds leave this file out.
using System;
using System.Collections;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The benchmark (Docs/project-status.md, "Performance"): start a dev build with  -perfrun <scenario>[:<variant>]  [-perfseconds N]  [-perfstay]  and it plays one fixed
    // scenario with no input, records every frame (PerfCapture), writes perf_<scenario>_<variant>.json into the persistent data folder, logs one PERFRESULT line and quits.
    // Tools/perf/run_perf.py drives it over adb and reads the files. Scenarios (default 30 s of recording after a 3 s settle):
    //   menu-idle       the main menu at rest (the device must be signed in once: nobody plays signed out)
    //   duel-idle       a 2v2 test-lab duel with nothing playing
    //   duel-fx         the same duel, the Card Lab's PLAY EFFECT moments one after the other (CardLab.PerfScript)
    //   builder-scroll  the deck builder, its card grid scrolled up and down by script (also any other scrolling screen: the biggest scroll area is driven)
    // Variants (what changes the cost; each is put back afterwards): default, bloom-off, reduce-fx, saver (Battery saver: 30 fps, bloom off, reduce on).
    // The screen never sleeps during a run, so a long run measures the same thing on every scenario.
    public sealed class PerfRun : MonoBehaviour
    {
        public static string Scenario { get; private set; } = "";
        public static bool Active => Scenario.Length > 0;

        private static string variant = "default";
        private static float seconds = 30f;
        private static bool stay;

        private PerfCapture capture;
        private ProfilerRecorder garbage;
        private bool recording;
        private float recordingSince;
        private ScrollRect scroll;
        private string note = "";
        private bool bloomBefore, reduceBefore, saverBefore, applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Scenario = ""; variant = "default"; seconds = 30f; stay = false; }

        // Before the scene loads, so the duel controller finds its mode in Start.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-perfrun");
            if (at < 0 || at + 1 >= args.Length) return;
            var parts = args[at + 1].Split(':');
            Scenario = parts[0];
            if (parts.Length > 1 && parts[1].Length > 0) variant = parts[1];
            int secondsAt = Array.IndexOf(args, "-perfseconds");
            if (secondsAt >= 0 && secondsAt + 1 < args.Length && float.TryParse(args[secondsAt + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) && s > 0) seconds = s;
            stay = Array.IndexOf(args, "-perfstay") >= 0;
            if (Scenario == "duel-idle" || Scenario == "duel-fx") DuelController.StartMode = DuelMode.TagTest;
            var host = new GameObject("PerfRun").AddComponent<PerfRun>();
            DontDestroyOnLoad(host.gameObject);
        }

        private void OnEnable() => garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        private void OnDisable() => garbage.Dispose();

        private IEnumerator Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            ApplyVariant();
            DuelController duel = null;
            float giveUp = Time.unscaledTime + 25f;
            switch (Scenario)
            {
                case "menu-idle": yield return new WaitForSecondsRealtime(3f); break;
                case "builder-scroll":
                    while (scroll == null && Time.unscaledTime < giveUp) { yield return null; scroll = BiggestScroll(); }
                    break;
                case "duel-idle":
                case "duel-fx":
                    while ((duel == null || duel.Engine == null || !duel.CanUseLab) && Time.unscaledTime < giveUp) { yield return null; if (duel == null) duel = FindFirstObjectByType<DuelController>(); }
                    break;
                default: Finish("unknown scenario " + Scenario); yield break;
            }
            if (Time.unscaledTime >= giveUp && (Scenario != "menu-idle")) { Finish("the scenario never became ready"); yield break; }
            yield return new WaitForSecondsRealtime(3f);   // settle: the first frames after a screen opens are not what the run is about

            capture = new PerfCapture((int)(seconds * 125f) + 600);
            recordingSince = Time.unscaledTime;
            recording = true;
            if (Scenario == "duel-fx" && duel != null) { var lab = duel.Lab; if (lab != null) StartCoroutine(lab.PerfScript(seconds, text => note = text)); else note = "no Card Lab"; }
            while (Time.unscaledTime - recordingSince < seconds) yield return null;
            recording = false;
            Finish("");
        }

        private void Update()
        {
            if (!recording) return;
            capture.Add(Time.unscaledDeltaTime, garbage.Valid ? garbage.LastValue : 0);
            if (scroll != null) scroll.verticalNormalizedPosition = 0.5f + 0.5f * Mathf.Sin((Time.unscaledTime - recordingSince) * 1.5f);   // the grid scrolls as a finger would
        }

        private static ScrollRect BiggestScroll()
        {
            ScrollRect best = null;
            float size = 0;
            foreach (var candidate in FindObjectsByType<ScrollRect>(FindObjectsSortMode.None))
            {
                if (candidate.content == null || candidate.viewport == null) continue;
                float excess = candidate.content.rect.height - candidate.viewport.rect.height;
                if (excess > size) { size = excess; best = candidate; }
            }
            return best;
        }

        private void ApplyVariant()
        {
            bloomBefore = PostFxSettings.BloomSetting(HudView.Compact);
            reduceBefore = ResponseSettings.ReduceFx;
            saverBefore = GameSettings.BatterySaver;
            applied = true;
            switch (variant)
            {
                case "bloom-off": PostFxSettings.SetBloom(false); break;
                case "reduce-fx": ResponseSettings.ReduceFx = true; break;
                case "saver": GameSettings.EnableBatterySaver(); break;
            }
        }

        private void RestoreVariant()
        {
            if (variant == "saver" && !saverBefore) GameSettings.DisableBatterySaver();
            PostFxSettings.SetBloom(bloomBefore);
            ResponseSettings.ReduceFx = reduceBefore;
        }

        private void Finish(string problem)
        {
            if (applied) RestoreVariant();
            string text = capture != null && problem == ""
                ? capture.ToJson(Scenario, variant, Application.targetFrameRate, note)
                : "{\"scenario\":\"" + Scenario + "\",\"variant\":\"" + variant + "\",\"note\":\"" + problem + "\"}";
            try { File.WriteAllText(Path.Combine(Application.persistentDataPath, $"perf_{Scenario}_{variant}.json"), text); }
            catch (Exception e) { Debug.Log("PERF could not write the file: " + e.Message); }
            Debug.Log("PERFRESULT " + text);
            if (!stay) Application.Quit();
        }
    }
}
#endif
