using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    public class ScreenMetricsTests
    {
        private static ScreenMetrics Plain(float w, float h) => ScreenMetrics.Of(w, h, new Rect(0, 0, w, h), false);

        [TestCase(1920, 1080, 1600, 900)]
        [TestCase(1280, 720, 1600, 900)]
        [TestCase(2400, 1080, 2000, 900)]
        [TestCase(1920, 1200, 1600, 1000)]
        [TestCase(1024, 768, 1600, 1200)]
        [TestCase(800, 600, 1600, 1200)]
        public void CanvasExpandsToTheScreenShapeAndNeverShrinksBelowTheReference(float w, float h, float canvasW, float canvasH)
        {
            var m = Plain(w, h);
            Assert.AreEqual(canvasW, m.FullWidth, 0.5f);
            Assert.AreEqual(canvasH, m.Height, 0.5f);
            Assert.AreEqual(canvasW, m.SafeWidth, 0.5f);
            Assert.AreEqual(0, m.ShiftX);
        }

        [Test]
        public void InsetsAreInCanvasUnits()
        {
            // 2400 x 1080 phone, scale 1.5 (the phone reference is 1280 x 720): a 100 px notch on the left, 60 px of rounded corner on the right, 20 px home bar, 10 px top.
            var m = ScreenMetrics.Of(2400, 1080, Rect.MinMaxRect(100, 20, 2340, 1070), true);
            Assert.AreEqual(100 / 1.5f, m.InsetLeft, 0.01f);
            Assert.AreEqual(60 / 1.5f, m.InsetRight, 0.01f);
            Assert.AreEqual(20 / 1.5f, m.InsetBottom, 0.01f);
            Assert.AreEqual(10 / 1.5f, m.InsetTop, 0.01f);
            Assert.AreEqual(1600 - 160 / 1.5f, m.SafeWidth, 0.01f);
            Assert.AreEqual(20 / 1.5f, m.ShiftX, 0.01f);
            Assert.IsTrue(m.Compact);
        }

        [Test]
        public void InsetsScaleWithTheCanvas()
        {
            // 640 x 360 is half the touch reference: 50 screen px are 100 canvas units.
            var m = ScreenMetrics.Of(640, 360, Rect.MinMaxRect(50, 0, 640, 360), true);
            Assert.AreEqual(100, m.InsetLeft, 0.01f);
            Assert.AreEqual(1180, m.SafeWidth, 0.5f, "the notch takes its 100 units out of the 1280");
        }

        [Test]
        public void UnknownScreenFallsBackToTheReference()
        {
            var m = ScreenMetrics.Of(0, 0, default, false);
            Assert.AreEqual(1600, m.FullWidth);
            Assert.AreEqual(900, m.Height);
            Assert.AreEqual(1280, ScreenMetrics.Of(0, 0, default, true).FullWidth);
        }

        [Test]
        public void SameLayoutIgnoresAFewUnitsButNotANewShape()
        {
            var hd = Plain(1920, 1080);
            Assert.IsTrue(hd.SameLayoutAs(Plain(1921, 1080)));
            Assert.IsFalse(hd.SameLayoutAs(Plain(1920, 1200)));
            Assert.IsFalse(hd.SameLayoutAs(Plain(2400, 1080)));
            Assert.IsFalse(hd.SameLayoutAs(ScreenMetrics.Of(1920, 1080, new Rect(0, 0, 1920, 1080), true)), "phone layout");
            Assert.IsFalse(hd.SameLayoutAs(ScreenMetrics.Of(1920, 1080, Rect.MinMaxRect(60, 0, 1920, 1080), false)), "a new safe area");
        }
    }
}
