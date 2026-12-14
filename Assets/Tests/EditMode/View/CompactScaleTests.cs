using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Touch (Compact) keeps the 1280 x 720 reference; a desktop has its own, 1600 x 900 (Jad, 2026-11-17: the 720-unit canvas has no room for the wide card viewer).
    // Either canvas expands to the screen's shape and never shrinks below its reference.
    public class CompactScaleTests
    {
        private static ScreenMetrics Of(float w, float h, bool compact) => ScreenMetrics.Of(w, h, new Rect(0, 0, w, h), compact);

        [TestCase(1920, 1080, 1280, 720, true)]
        [TestCase(2400, 1080, 1600, 720, true)]
        [TestCase(1920, 1200, 1280, 800, true)]
        [TestCase(1024, 768, 1280, 960, true)]
        [TestCase(1280, 720, 1280, 720, true)]
        [TestCase(1920, 1080, 1600, 900, false)]
        [TestCase(2400, 1080, 2000, 900, false)]
        [TestCase(1920, 1200, 1600, 1000, false)]
        [TestCase(1024, 768, 1600, 1200, false)]
        [TestCase(1280, 720, 1600, 900, false)]
        public void TheCanvasExpandsFromTheReferenceOfItsKind(float w, float h, float canvasW, float canvasH, bool compact)
        {
            var m = Of(w, h, compact);
            Assert.AreEqual(canvasW, m.FullWidth, 0.5f);
            Assert.AreEqual(canvasH, m.Height, 0.5f);
        }

        [Test]
        public void AUnitIsOneAndAHalfPixelsOn1080pForTouchAndOneAndAFifthForADesktop()
        {
            Assert.AreEqual(1.5f, Of(2400, 1080, true).Scale, 1e-4f);
            Assert.AreEqual(1.5f, Of(1920, 1080, true).Scale, 1e-4f);
            Assert.AreEqual(1f, Of(1280, 720, true).Scale, 1e-4f);
            Assert.AreEqual(1.2f, Of(2400, 1080, false).Scale, 1e-4f);
            Assert.AreEqual(1.2f, Of(1920, 1080, false).Scale, 1e-4f);
            Assert.AreEqual(0.8f, Of(1280, 720, false).Scale, 1e-4f);
        }

        [Test]
        public void TheScalerIsToldTheReferenceOfItsKind()
        {
            Assert.AreEqual(new Vector2(1280, 720), ScreenMetrics.ReferenceResolution(true));
            Assert.AreEqual(new Vector2(1600, 900), ScreenMetrics.ReferenceResolution(false));
        }

        // On a 6.5 inch phone (2400 x 1080 pixels, 20:9) one screen pixel is 0.0627 mm. The smallest text must be about 1.6 mm high there to be read at arm's length.
        [Test]
        public void TheSmallestTextOnAPhoneIsAtLeast16TenthsOfAMillimetre()
        {
            const float diagonalInches = 6.5f, w = 2400, h = 1080;
            float mmPerPixel = diagonalInches * 25.4f / Mathf.Sqrt(w * w + h * h);
            var m = Of(w, h, true);
            Assert.GreaterOrEqual(UiTheme.MinTextSize * m.Scale * mmPerPixel, 1.6f);
        }
    }
}
