using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The host's send loop under a fake clock: a burst of lines, one pause of a given length after the k-th line, then the catch-up. Counts the lines
    // the relay would see in its worst window (it cuts a host above 400 lines in a second): in a fixed window that starts at a line, and in any
    // second whatever the alignment. No sockets, no waiting.
    public class RelaySendPacerTests
    {
        private const int RelayLimit = 400, Burst = 900;

        private static List<long> Send(int limit, int afterLine, int pauseMs)
        {
            long now = 0;
            var pacer = new RelaySendPacer(limit, () => now);
            var sends = new List<long>();
            for (int i = 0; i < Burst; i++)
            {
                if (i == afterLine) now += pauseMs;   // the thread does not run (GC, a phone's network change)
                now += pacer.NextDelay();
                sends.Add(now);
            }
            return sends;
        }

        private static int WorstFixedWindow(List<long> sends)
        {
            int worst = 0, count = 0;
            long start = long.MinValue;
            foreach (long t in sends)
            {
                if (start == long.MinValue || t - start >= 1000) { start = t; count = 0; }
                worst = System.Math.Max(worst, ++count);
            }
            return worst;
        }

        private static int WorstSecond(List<long> sends)
        {
            int worst = 0;
            for (int i = 0, j = 0; i < sends.Count; i++)
            {
                while (sends[i] - sends[j] >= 1000) j++;
                worst = System.Math.Max(worst, i - j + 1);
            }
            return worst;
        }

        private static int Worst(int limit, System.Func<List<long>, int> measure, int pauseMs) =>
            Enumerable.Range(0, Burst + 1).Max(k => measure(Send(limit, k, pauseMs)));

        [TestCase(0)]
        [TestCase(500)]
        [TestCase(990)]
        [TestCase(1500)]
        public void TheHostStaysUnderTheRelaysLimitWhateverTheAlignmentAfterAPauseAndCatchUp(int pauseMs)
        {
            int limit = RelayWire.HostLinesPerSecond;
            Assert.LessOrEqual(Worst(limit, WorstFixedWindow, pauseMs), RelayLimit, "in the relay's fixed window");
            Assert.LessOrEqual(Worst(limit, WorstSecond, pauseMs), RelayLimit, "in any second");
        }

        // The cause of the old 300: a pause shorter than a second keeps the window, so the rest of it and the next whole window leave together (2 x 300).
        [Test]
        public void ThreeHundredALineWouldBeCutAfterAPauseJustUnderASecond()
        {
            Assert.AreEqual(600, Worst(300, WorstFixedWindow, 990));
            Assert.AreEqual(600, Worst(300, WorstSecond, 990));
        }

        [Test]
        public void TheBurstKeepsItsRate()
        {
            var sends = Send(RelayWire.HostLinesPerSecond, -1, 0);
            Assert.AreEqual(RelayWire.HostLinesPerSecond, WorstSecond(sends), "a window's worth a second, never more");
            Assert.AreEqual(sends.OrderBy(t => t), sends, "in order");
        }
    }
}
