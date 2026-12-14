using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Phase 3: the frame-time overlay's maths (dev builds) and the rules of the bloom volume.
    public class PostFxAndStatsTests
    {
        // ---- frame statistics over the last 2 seconds ----

        [Test]
        [Category("FrameStats")]
        public void TheAverageAndTheWorstFrameAreOverTheLastTwoSeconds()
        {
            var stats = new FrameStats();
            float now = 0;
            for (int i = 0; i < 100; i++) { now += 0.010f; stats.Add(now, 0.010f, 0); }   // 1 s of 10 ms frames
            now += 0.050f; stats.Add(now, 0.050f, 0);                                         // one 50 ms hitch
            Assert.AreEqual(101, stats.Count);
            Assert.AreEqual(50f, stats.WorstMs, 0.01f);
            Assert.AreEqual((100 * 10f + 50f) / 101, stats.AverageMs, 0.01f);
        }

        [Test]
        [Category("FrameStats")]
        public void FramesOlderThanTwoSecondsAreForgotten()
        {
            var stats = new FrameStats();
            stats.Add(0.05f, 0.050f, 4000);                                   // a slow frame with garbage, at the start
            float now = 0.05f;
            for (int i = 0; i < 250; i++) { now += 0.016f; stats.Add(now, 0.016f, 0); }   // 4 s later
            Assert.AreEqual(16f, stats.WorstMs, 0.01f, "the old hitch is out of the window");
            Assert.AreEqual(0f, stats.AverageGcBytes, 0.01f, "and so is its garbage");
            Assert.LessOrEqual(stats.Count, Mathf.CeilToInt(FrameStats.WindowSeconds / 0.016f) + 1);
        }

        [Test]
        [Category("FrameStats")]
        public void TheGarbageIsAveragedPerFrame()
        {
            var stats = new FrameStats();
            stats.Add(0.016f, 0.016f, 100);
            stats.Add(0.032f, 0.016f, 300);
            Assert.AreEqual(200f, stats.AverageGcBytes, 0.01f);
        }

        [Test]
        [Category("FrameStats")]
        public void AVeryFastScreenNeverOverflowsTheBuffer()
        {
            var stats = new FrameStats();
            float now = 0;
            for (int i = 0; i < 5000; i++) { now += 0.0002f; stats.Add(now, 0.0002f, 0); }   // 5000 fps for 1 s
            Assert.LessOrEqual(stats.Count, FrameStats.Capacity);
            Assert.AreEqual(0.2f, stats.AverageMs, 0.001f);
        }

        [Test]
        [Category("FrameStats")]
        public void AnEmptyWindowReadsZero()
        {
            var stats = new FrameStats();
            Assert.AreEqual(0, stats.Count);
            Assert.AreEqual(0f, stats.AverageMs);
            Assert.AreEqual(0f, stats.WorstMs);
        }

        // ---- bloom ----

        [TestCase(false, true)]   // a desktop: on by default
        [TestCase(true, false)]   // a phone: off by default
        [Category("PostFx")]
        public void BloomIsOnByDefaultOnADesktopAndOffOnAPhone(bool compact, bool on)
        {
            Assert.AreEqual(on, PostFxSettings.BloomDefault(compact));
        }

        [TestCase(true, false, true, true)]
        [TestCase(true, true, true, false)]    // Reduce shake and flashes turns it off
        [TestCase(false, false, true, false)]  // the setting is off
        [TestCase(true, false, false, false)]  // effects off (the tests, a headless run)
        [Category("PostFx")]
        public void BloomRunsOnlyWhenTheSettingIsOnAndEffectsAreNotReduced(bool setting, bool reduceFx, bool effects, bool runs)
        {
            Assert.AreEqual(runs, PostFxSettings.BloomActive(setting, reduceFx, effects));
        }

        [Test]
        [Category("PostFx")]
        public void TheSettingIsSavedAndOverridesTheDefault()
        {
            string saved = PlayerPrefs.HasKey(PostFxSettings.Key) ? PlayerPrefs.GetInt(PostFxSettings.Key).ToString() : null;
            try
            {
                PlayerPrefs.DeleteKey(PostFxSettings.Key);
                Assert.IsFalse(PostFxSettings.BloomSetting(compact: true));
                Assert.IsTrue(PostFxSettings.BloomSetting(compact: false));
                PostFxSettings.SetBloom(true);
                Assert.IsTrue(PostFxSettings.BloomSetting(compact: true), "a phone player who turned it on keeps it on");
                PostFxSettings.SetBloom(false);
                Assert.IsFalse(PostFxSettings.BloomSetting(compact: false));
            }
            finally
            {
                if (saved == null) PlayerPrefs.DeleteKey(PostFxSettings.Key); else PlayerPrefs.SetInt(PostFxSettings.Key, int.Parse(saved));
            }
        }

        // Post-processing only reaches what a camera draws: the canvas must be Screen Space - Camera whenever the board is tilted or bloom runs.
        [TestCase(false, false, true)]   // tilted desktop board
        [TestCase(false, true, true)]
        [TestCase(true, true, true)]     // a flat board (phone) with bloom on: the camera draws the canvas
        [TestCase(true, false, false)]   // a flat board without bloom: Screen Space - Overlay, no camera cost
        [Category("PostFx")]
        public void TheCanvasIsDrawnByTheCameraWhenTheBoardIsTiltedOrBloomRuns(bool tiltOff, bool bloom, bool camera)
        {
            Assert.AreEqual(camera, PostFxSettings.CanvasNeedsCamera(tiltOff, bloom));
        }
    }
}
