using System.Diagnostics;
using Debug = UnityEngine.Debug;

namespace DuelChaos.View
{
    // Where the time of opening a screen goes (the deck builder): Begin, Mark("what") after each step, Done. Every call is removed from a release build
    // (Conditional), so nothing here costs a thing there. With -menutiming the first frame after Done is logged too (MenuTiming.Report).
    public static class OpenTiming
    {
        private static readonly Stopwatch watch = new Stopwatch();
        private static string steps = "";
        private static double last;

        public static bool Active { get; private set; }
        public static double TotalMs => watch.Elapsed.TotalMilliseconds;

        [Conditional("DEVTOOLS"), Conditional("UNITY_EDITOR")]
        public static void Begin(string name)
        {
            watch.Restart();
            steps = name + ":";
            last = 0;
            Active = true;
        }

        [Conditional("DEVTOOLS"), Conditional("UNITY_EDITOR")]
        public static void Mark(string what)
        {
            if (!Active) return;
            double now = watch.Elapsed.TotalMilliseconds;
            steps += $" {what}={now - last:0.0}";
            last = now;
        }

        [Conditional("DEVTOOLS"), Conditional("UNITY_EDITOR")]
        public static void Done()
        {
            if (!Active) return;
            Mark("rest");
            Debug.Log($"OPENTIMING {steps} (ms) total={watch.Elapsed.TotalMilliseconds:0.0}ms");
        }

        public static void Stop() => Active = false;
    }
}

#if DEVTOOLS || UNITY_EDITOR
namespace DuelChaos.View
{
    using System;
    using System.Collections;
    using System.Linq;
    using UnityEngine;
    using Unity.Profiling;
    using UnityEngine.Profiling;

    // Dev builds only: one log line when the first menu is ready (time since launch, memory), and a second one after two seconds of idling in it.
    // With -menutiming the player quits after that, so a script can read the lines (add -logFile <path>).
    public static class MenuTiming
    {
        public static void Report(MonoBehaviour host)
        {
            Log("MENUREADY");
            if (OpenTiming.Active) host.StartCoroutine(FirstFrame());
            host.StartCoroutine(Later());
        }

        // -clickdecks: leave the menu alone for a few seconds (as a person looks at it), then do what a tap on DECK BUILDER does and log the time from the tap
        // to the end of the first frame that draws the builder. Quits two seconds later.
        public static IEnumerator ClickBuilder(Transform screen, Action open)
        {
            yield return new WaitForSecondsRealtime(4f);
            Log("MEM before the tap");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var picker = screen.Find("ModePicker");
            if (picker != null) Ui.Discard(picker.gameObject);
            open();
            yield return new WaitForEndOfFrame();
            Debug.Log($"CLICKTIMING tap to first drawn frame {watch.Elapsed.TotalMilliseconds:0.0}ms");
            yield return new WaitForSecondsRealtime(1f);
            Log("MEM with the builder open");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        // From the start of the screen's construction to the end of the first frame that draws it (the layout rebuild and the render submit included).
        private static IEnumerator FirstFrame()
        {
            yield return new WaitForEndOfFrame();
            Debug.Log($"OPENTIMING first drawn frame {OpenTiming.TotalMs:0.0}ms after the start of the build");
            OpenTiming.Stop();
        }

        // The same numbers as the frame-time overlay (FrameStats): the frames of the 2 idle seconds, average, worst, garbage per frame.
        private static IEnumerator Later()
        {
            var stats = new FrameStats();
            var garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return new WaitForSecondsRealtime(0.5f);   // (the first frames are the launch, not the idle menu)
            float end = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                stats.Add(Time.realtimeSinceStartup, Time.unscaledDeltaTime, garbage.Valid ? garbage.LastValue : 0);
            }
            garbage.Dispose();
            Log("MENUIDLE");
            Debug.Log($"MENUFRAMES avg={stats.AverageMs:0.00}ms worst={stats.WorstMs:0.0}ms gc={stats.AverageGcBytes:0}B/frame frames={stats.Count}");
            if (Environment.GetCommandLineArgs().Contains("-menutiming") && !Environment.GetCommandLineArgs().Contains("-clickdecks")) Application.Quit();
        }

        private static void Log(string tag) =>
            Debug.Log($"{tag} t={Time.realtimeSinceStartup:0.000}s frame={Time.frameCount} allocated={Profiler.GetTotalAllocatedMemoryLong() / 1048576f:0.0}MB " +
                      $"managed={GC.GetTotalMemory(false) / 1048576f:0.0}MB objects={UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length}");
    }
}
#endif
