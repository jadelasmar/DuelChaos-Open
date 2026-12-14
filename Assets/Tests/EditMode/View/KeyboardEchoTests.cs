using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The typed-text bar above the phone keyboard, the chamfered button glow and the phone turn line.
    public class KeyboardEchoTests
    {
        [TestCase(2400, 1080, 520f)]
        [TestCase(1920, 1080, 440f)]
        [TestCase(1024, 768, 400f)]
        public void TheBarSitsOnTheKeyboardsTopEdgeInsideTheSafeArea(int w, int h, float keyboardPx)
        {
            var safe = new Rect(60, 0, w - 120, h - 40);   // a notch left and right, a status strip on top
            var m = ScreenMetrics.Of(w, h, safe, true);
            var bar = KeyboardEcho.BarRect(m, keyboardPx);
            float keyboardTop = m.Height - keyboardPx / m.Scale;
            Assert.LessOrEqual(bar.yMax, keyboardTop + 0.01f, "never under the keyboard");
            Assert.GreaterOrEqual(bar.yMin, m.InsetTop - 0.01f);
            Assert.GreaterOrEqual(bar.xMin, m.InsetLeft - 0.01f);
            Assert.LessOrEqual(bar.xMax, m.FullWidth - m.InsetRight + 0.01f);
            Assert.GreaterOrEqual(bar.height, 48f);
        }

        [Test]
        public void WithoutAKeyboardHeightTheBarSitsAtTheTopOfTheSafeArea()
        {
            var m = ScreenMetrics.Of(2400, 1080, new Rect(0, 0, 2400, 1040), true);
            var bar = KeyboardEcho.BarRect(m, 0);
            Assert.AreEqual(m.InsetTop, bar.y, 0.01f);
            Assert.Greater(bar.width, 0);
        }

        [Test]
        public void AKeyboardTallerThanTheScreenKeepsTheBarInTheSafeArea()
        {
            var m = ScreenMetrics.Of(2400, 1080, new Rect(0, 0, 2400, 1080), true);
            Assert.GreaterOrEqual(KeyboardEcho.BarRect(m, 1000).yMin, m.InsetTop);
        }

        [Test]
        public void TheChamferGlowIsMadeOnceForACutAndHasTheCutCorners()
        {
            Assert.AreSame(UiSprites.ChamferGlow(10), UiSprites.ChamferGlow(10));
            Assert.AreNotSame(UiSprites.ChamferGlow(10), UiSprites.ChamferGlow(16));
            var sprite = UiSprites.ChamferGlow(10);
            var pixels = sprite.texture.GetPixels32();
            int size = sprite.texture.width, margin = Mathf.RoundToInt(UiSprites.GlowMargin);
            Color32 At(int x, int y) => pixels[y * size + x];
            Assert.Greater(At(size / 2, size - 1 - margin).a, 200, "the edge line (top, straight part)");
            Assert.Greater(At(size / 2, size - 1 - margin + 3).a, 20, "a halo outside the edge");
            Assert.Less(At(margin + 1, size - 1 - margin - 1).a, 60, "the top-left corner is cut, not filled");
            Assert.AreEqual(sprite.border.x, 10 + margin + 2, 0.01f);
        }

        [Test]
        public void ThePhoneTurnLineFitsItsBoxAt18Units()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var t = Ui.Text(s.Screen, "Probe", "TURN 12 · OPPONENT", 18, Color.white, Ui.Theme.bodyBold);
                t.characterSpacing = 2;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                Assert.GreaterOrEqual(t.fontSize, UiTheme.MinTextSize);
                Assert.LessOrEqual(t.GetPreferredValues(t.text).x, 200f, "the longest first line of the phone banner");
            }
        }
    }
}
