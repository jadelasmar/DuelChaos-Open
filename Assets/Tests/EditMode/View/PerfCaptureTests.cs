using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The numbers of the benchmark (PerfCapture): percentiles by nearest rank, hitches, garbage per frame, a full buffer, and no garbage while recording.
    public class PerfCaptureTests
    {
        private static PerfCapture Frames(int count, int capacity = 1000)
        {
            var capture = new PerfCapture(capacity);
            for (int i = 1; i <= count; i++) capture.Add(i / 1000f, 0);   // 1 ms, 2 ms ... count ms
            return capture;
        }

        [Test]
        public void Average_worst_and_percentiles_of_known_frames()
        {
            var c = Frames(100);
            Assert.AreEqual(100, c.Count);
            Assert.AreEqual(50.5f, c.AverageMs, 1e-3f);
            Assert.AreEqual(100f, c.WorstMs, 1e-3f);
            Assert.AreEqual(50f, c.Percentile(0.5f), 1e-3f);
            Assert.AreEqual(95f, c.Percentile(0.95f), 1e-3f);
            Assert.AreEqual(99f, c.Percentile(0.99f), 1e-3f);
        }

        [Test]
        public void Hitches_are_the_frames_over_33_ms()
        {
            Assert.AreEqual(67, Frames(100).Hitches);   // 34 .. 100 ms
            Assert.AreEqual(0, Frames(33).Hitches);
        }

        [Test]
        public void Garbage_is_averaged_over_the_frames()
        {
            var c = new PerfCapture(10);
            c.Add(0.016f, 100); c.Add(0.016f, 0); c.Add(0.016f, 0); c.Add(0.016f, 100);
            Assert.AreEqual(50f, c.GarbagePerFrame, 1e-3f);
        }

        [Test]
        public void An_empty_capture_says_zero_and_a_full_buffer_drops_the_extra_frames()
        {
            var empty = new PerfCapture(5);
            Assert.AreEqual(0f, empty.AverageMs); Assert.AreEqual(0f, empty.Percentile(0.99f)); Assert.AreEqual(0, empty.Hitches);
            var full = Frames(20, 5);
            Assert.AreEqual(5, full.Count);
            Assert.AreEqual(5f, full.WorstMs, 1e-3f);
        }

        [Test]
        public void The_json_of_a_run_carries_the_numbers_and_null_for_a_timing_the_device_does_not_give()
        {
            string json = Frames(10).ToJson("duel-idle", "bloom-off", 60, "note");
            StringAssert.Contains("\"scenario\":\"duel-idle\"", json);
            StringAssert.Contains("\"variant\":\"bloom-off\"", json);
            StringAssert.Contains("\"frames\":10", json);
            StringAssert.Contains("\"p99Ms\":10.00", json);
            StringAssert.Contains("\"gpuMs\":null", json);
        }

        [Test]
        public void Recording_a_frame_makes_no_garbage()
        {
            var c = new PerfCapture(AllocationMeter.Loops + 10);
            c.Add(0.016f, 0);   // (the first call may set up the frame-timing buffers)
            long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) c.Add(0.016f, 0); });
            Assert.AreEqual(0, made);
        }
    }
}
