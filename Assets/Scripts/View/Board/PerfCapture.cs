#if DEVTOOLS || UNITY_EDITOR
// Dev tools: compiled into the Editor and development builds only (the build script sets DEVTOOLS). Release builds leave this file out.
using System;
using System.Text;
using UnityEngine;

namespace DuelChaos.View
{
    // The numbers of one benchmark run (PerfRun): every frame time of the run in a buffer made before it starts, so recording a frame makes no garbage, then the average,
    // the 50th / 95th / 99th percentile, the worst frame, the frames over 33 ms (hitches) and the garbage per frame. The CPU and GPU time of the frame come from Unity's
    // FrameTimingManager where the phone's driver gives them (n/a otherwise). Percentiles are worked out once, at the end.
    public sealed class PerfCapture
    {
        public const float HitchMs = 33.4f;

        private readonly float[] ms;
        private readonly FrameTiming[] timing = new FrameTiming[1];
        private long garbage;
        private double cpuSum, gpuSum;
        private int cpuFrames, gpuFrames;

        public int Count { get; private set; }
        public int Capacity => ms.Length;

        public PerfCapture(int capacity) { ms = new float[Math.Max(1, capacity)]; }

        // One frame: its length in seconds and the garbage it made. A full buffer drops the frame (the run is longer than planned).
        public void Add(float deltaSeconds, long gcBytes)
        {
            if (Count >= ms.Length) return;
            ms[Count++] = deltaSeconds * 1000f;
            garbage += gcBytes;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) == 0) return;
            if (timing[0].cpuFrameTime > 0) { cpuSum += timing[0].cpuFrameTime; cpuFrames++; }
            if (timing[0].gpuFrameTime > 0) { gpuSum += timing[0].gpuFrameTime; gpuFrames++; }
        }

        public float AverageMs
        {
            get
            {
                if (Count == 0) return 0;
                double sum = 0;
                for (int i = 0; i < Count; i++) sum += ms[i];
                return (float)(sum / Count);
            }
        }

        public float WorstMs
        {
            get
            {
                float worst = 0;
                for (int i = 0; i < Count; i++) if (ms[i] > worst) worst = ms[i];
                return worst;
            }
        }

        public int Hitches
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Count; i++) if (ms[i] > HitchMs) n++;
                return n;
            }
        }

        public float GarbagePerFrame => Count == 0 ? 0 : (float)garbage / Count;

        // The frame time that p (0..1) of the frames stay under (nearest rank). Sorts a copy: call it at the end of a run, not every frame.
        public float Percentile(float p)
        {
            if (Count == 0) return 0;
            var sorted = new float[Count];
            Array.Copy(ms, sorted, Count);
            Array.Sort(sorted);
            int rank = Mathf.Clamp(Mathf.CeilToInt(p * Count) - 1, 0, Count - 1);
            return sorted[rank];
        }

        // One JSON object for the run (also the PERFRESULT line the PC reads from logcat).
        public string ToJson(string scenario, string variant, int targetFps, string note = "")
        {
            string Timing(double sum, int frames) => frames == 0 ? "null" : (sum / frames).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            string F(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            var b = new StringBuilder();
            b.Append("{\"scenario\":\"").Append(scenario).Append("\",\"variant\":\"").Append(variant).Append("\",\"device\":\"").Append(SystemInfo.deviceModel.Replace("\"", ""))
             .Append("\",\"screen\":\"").Append(Screen.width).Append('x').Append(Screen.height).Append("\",\"targetFps\":").Append(targetFps)
             .Append(",\"frames\":").Append(Count).Append(",\"avgMs\":").Append(F(AverageMs)).Append(",\"p50Ms\":").Append(F(Percentile(0.5f)))
             .Append(",\"p95Ms\":").Append(F(Percentile(0.95f))).Append(",\"p99Ms\":").Append(F(Percentile(0.99f))).Append(",\"worstMs\":").Append(F(WorstMs))
             .Append(",\"hitches\":").Append(Hitches).Append(",\"gcBytesPerFrame\":").Append(F(GarbagePerFrame))
             .Append(",\"cpuMs\":").Append(Timing(cpuSum, cpuFrames)).Append(",\"gpuMs\":").Append(Timing(gpuSum, gpuFrames))
             .Append(",\"note\":\"").Append(note.Replace("\"", "'")).Append("\"}");
            return b.ToString();
        }
    }
}
#endif
