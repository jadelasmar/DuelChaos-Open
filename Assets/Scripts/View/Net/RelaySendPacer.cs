using System;

namespace DuelChaos.View
{
    // Paces the lines of one relay socket under the relay's per-second limit. At most `limit` lines per window; a window lasts at least a second and
    // restarts at the first line after it. A pause shorter than a second does not restart it, so the rest of the old window and a whole new window can
    // leave together: up to 2 x limit in any second. That is why the limit is half of what the relay allows. The clock is a parameter so a test can
    // drive stalls without waiting.
    public sealed class RelaySendPacer
    {
        private readonly int limit;
        private readonly Func<long> clockMilliseconds;
        private long windowStart;
        private int sent;

        public RelaySendPacer(int limit, Func<long> clockMilliseconds)
        {
            this.limit = limit;
            this.clockMilliseconds = clockMilliseconds;
            windowStart = clockMilliseconds();
        }

        // Milliseconds to wait before the next line goes out (0 = now); counts that line as sent.
        public int NextDelay()
        {
            long now = clockMilliseconds();
            if (now - windowStart >= 1000) { windowStart = now; sent = 0; }
            int wait = 0;
            if (sent >= limit)
            {
                wait = (int)Math.Max(1, 1000 - (now - windowStart));
                windowStart = now + wait;
                sent = 0;
            }
            sent++;
            return wait;
        }
    }
}
