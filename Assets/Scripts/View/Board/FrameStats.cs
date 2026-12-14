#if DEVTOOLS || UNITY_EDITOR
// Dev tools: compiled into the Editor and development builds only (the build script sets DEVTOOLS). Release builds leave this file out.
namespace DuelChaos.View
{
    // The numbers of the frame-time overlay (DevStatsOverlay): the frames of the last WindowSeconds in a ring, their average and worst time and the
    // average garbage per frame. A fixed buffer: adding a frame makes nothing.
    public sealed class FrameStats
    {
        public const float WindowSeconds = 2f;
        public const int Capacity = 1024;   // 2 s at 512 fps; a faster screen keeps only the newest frames

        private readonly float[] at = new float[Capacity], seconds = new float[Capacity];
        private readonly long[] garbage = new long[Capacity];
        private int head, count;   // head = where the next frame goes

        public int Count => count;

        public void Add(float now, float deltaSeconds, long gcBytes)
        {
            at[head] = now;
            seconds[head] = deltaSeconds;
            garbage[head] = gcBytes;
            head = (head + 1) % Capacity;
            if (count < Capacity) count++;
            while (count > 0 && at[Oldest] < now - WindowSeconds) count--;   // forget what left the window
        }

        private int Oldest => (head - count + Capacity) % Capacity;
        private int Index(int i) => (Oldest + i) % Capacity;

        public float AverageMs
        {
            get
            {
                if (count == 0) return 0;
                double sum = 0;
                for (int i = 0; i < count; i++) sum += seconds[Index(i)];
                return (float)(sum / count * 1000);
            }
        }

        public float WorstMs
        {
            get
            {
                float worst = 0;
                for (int i = 0; i < count; i++) if (seconds[Index(i)] > worst) worst = seconds[Index(i)];
                return worst * 1000;
            }
        }

        public float AverageGcBytes
        {
            get
            {
                if (count == 0) return 0;
                double sum = 0;
                for (int i = 0; i < count; i++) sum += garbage[Index(i)];
                return (float)(sum / count);
            }
        }
    }
}
#endif
