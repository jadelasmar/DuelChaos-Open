using System;
using NUnit.Framework;
using Unity.Profiling;

namespace DuelChaos.View.Tests
{
    // How many managed bytes a piece of code makes. GC.GetAllocatedBytesForCurrentThread reads 0 under Unity's Mono and the size of the Mono heap grows in
    // big steps, so neither can see a few kilobytes. The Profiler's "GC Allocated In Frame" counter adds up every allocation of the frame as it happens;
    // a test runs inside one frame, so the difference of two readings is what the code in between made.
    public static class AllocationMeter
    {
        public const int Loops = 1000;   // how often a test repeats the code it measures

        public static long Measure(Action action)
        {
            using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long before = recorder.CurrentValue;
                action();
                return recorder.CurrentValue - before;
            }
        }
    }

    public class AllocationMeterTests
    {
        [Test]
        [Category("MotionFlaps")]
        public void TheMeterSeesAStringThatIsMadeAndNothingWhenNothingIsMade()
        {
            int number = 8000;
            string keep = null;
            long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) keep = (number + i).ToString(); });
            Assert.Greater(made, 20000, "1000 strings of four characters are about 30 bytes each: " + keep);
            // The counter is the whole frame's: the Editor's own work (the MCP bridge polling, for one) can land in a reading. The least of three is the code's own.
            long none = long.MaxValue;
            for (int attempt = 0; attempt < 3 && none != 0; attempt++)
                none = System.Math.Min(none, AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) number += i; }));
            Assert.AreEqual(0, none, "a loop that makes no object makes no bytes");
        }
    }
}
