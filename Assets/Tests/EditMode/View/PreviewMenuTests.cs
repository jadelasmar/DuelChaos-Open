using NUnit.Framework;
using UnityEngine;
using DuelChaos.View.Editor;

namespace DuelChaos.View.Tests
{
    // DuelChaos > Preview sets the static overrides of ScreenMetrics; the notch keeps its shape at any window size.
    public class PreviewMenuTests
    {
        private bool? previousCompact;
        private Rect? previousSafe;

        [SetUp]
        public void SetUp()
        {
            previousCompact = ScreenMetrics.CompactOverride;
            previousSafe = ScreenMetrics.SafeAreaOverride;
        }

        [TearDown]
        public void TearDown()
        {
            ScreenMetrics.CompactOverride = previousCompact;
            ScreenMetrics.SafeAreaOverride = previousSafe;
        }

        [Test]
        public void TheNotchOfThePretendDeviceMatchesAnIPhone13ProInLandscape()
        {
            var safe = PreviewMenu.NotchSafeArea(2532, 1170);
            Assert.AreEqual(141f, safe.xMin, 0.5f);
            Assert.AreEqual(63f, safe.yMin, 0.5f);
            Assert.AreEqual(2391f, safe.xMax, 0.5f);
            Assert.AreEqual(1170f, safe.yMax, 0.5f);
        }

        [TestCase(2400, 1080)]
        [TestCase(1920, 1200)]
        [TestCase(1024, 768)]
        public void TheNotchIsTheSameShareOfTheScreenAtAnySize(int w, int h)
        {
            var safe = PreviewMenu.NotchSafeArea(w, h);
            Assert.AreEqual(141f / 2532f, safe.xMin / w, 0.001f, "left share");
            Assert.AreEqual(141f / 2532f, (w - safe.xMax) / w, 0.001f, "right share");
            Assert.AreEqual(63f / 1170f, safe.yMin / h, 0.001f, "bottom share");
            Assert.AreEqual(h, safe.yMax, 0.01f, "no top inset in landscape");
        }

        [Test]
        public void SwitchedOnItSetsBothOverrides()
        {
            PreviewMenu.Apply(true, true, 2400, 1080);
            Assert.AreEqual(true, ScreenMetrics.CompactOverride);
            Assert.AreEqual(PreviewMenu.NotchSafeArea(2400, 1080), ScreenMetrics.SafeAreaOverride);
        }

        [Test]
        public void SwitchedOffItGivesTheRealScreenBack()
        {
            ScreenMetrics.CompactOverride = true;
            ScreenMetrics.SafeAreaOverride = new Rect(10, 10, 100, 100);
            PreviewMenu.Apply(false, false, 2400, 1080);
            Assert.IsNull(ScreenMetrics.CompactOverride, "null = the platform decides");
            Assert.IsNull(ScreenMetrics.SafeAreaOverride, "null = the real safe area");
        }

        [Test]
        public void TheTwoSwitchesWorkApart()
        {
            PreviewMenu.Apply(true, false, 1920, 1080);
            Assert.AreEqual(true, ScreenMetrics.CompactOverride);
            Assert.IsNull(ScreenMetrics.SafeAreaOverride);
            PreviewMenu.Apply(false, true, 1920, 1080);
            Assert.IsNull(ScreenMetrics.CompactOverride);
            Assert.IsNotNull(ScreenMetrics.SafeAreaOverride);
        }

        [Test]
        public void AResizeNeverResetsAnOverrideATestSet()
        {
            ScreenMetrics.CompactOverride = true;
            ScreenMetrics.SafeAreaOverride = new Rect(10, 10, 100, 100);
            PreviewMenu.FollowResize(false, 1280, 720);
            Assert.AreEqual(true, ScreenMetrics.CompactOverride, "the Game view changed size in the middle of a Play test");
            Assert.AreEqual(new Rect(10, 10, 100, 100), ScreenMetrics.SafeAreaOverride, "the notch preview is off: nothing to follow");
        }

        [Test]
        public void AResizeMovesTheNotchWhenThePreviewIsOn()
        {
            ScreenMetrics.CompactOverride = true;
            PreviewMenu.FollowResize(true, 2400, 1080);
            Assert.AreEqual(PreviewMenu.NotchSafeArea(2400, 1080), ScreenMetrics.SafeAreaOverride);
            Assert.AreEqual(true, ScreenMetrics.CompactOverride);
        }
    }
}
