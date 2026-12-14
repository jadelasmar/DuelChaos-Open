using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The Screen root IS the safe area (DuelController.BuildScreen: SafeWidth x SafeHeight, shifted off the notch), so the controls that rest on
    // its edges must not cut the insets a second time.
    public class SafeLayoutTests
    {
        private const float BarH = 72, BarMargin = 10, DrawerH = 378;

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var (w, h) in new[] { (2400, 1080), (1920, 1080) })
                foreach (var (top, bottom) in new[] { (0, 58), (40, 58), (40, 0) })
                    yield return new TestCaseData(w, h, top, bottom).SetName($"{w}x{h}_top{top}_bottom{bottom}");
        }

        private static ScreenMetrics Notched(int w, int h, int top, int bottom) =>
            ScreenMetrics.Of(w, h, Rect.MinMaxRect(0, bottom, w, h - top), true);   // safe area in pixels, y from the bottom; scale is 1 at both shapes

        // The root as the layout sees it: centred pivot, as wide and as tall as the safe area.
        private static Rect Root(ScreenMetrics m) => new Rect(-m.SafeWidth / 2, -m.SafeHeight / 2, m.SafeWidth, m.SafeHeight);

        [TestCaseSource(nameof(Cases))]
        public void QuestionAreaSpansTheRootHeight(int w, int h, int top, int bottom)
        {
            var m = Notched(w, h, top, bottom);
            var area = SafeLayout.BoardArea(Root(m), 336, m.SafeWidth - 336);
            Assert.AreEqual(Root(m).yMin, area.yMin, 0.01f, "bottom edge");
            Assert.AreEqual(Root(m).yMax, area.yMax, 0.01f, "top edge");
        }

        [TestCaseSource(nameof(Cases))]
        public void PromptBarRestsOnTheBottomOfTheRoot(int w, int h, int top, int bottom)
        {
            var m = Notched(w, h, top, bottom);
            float y = SafeLayout.BarY(m.SafeHeight, false, BarH, BarMargin);
            Assert.AreEqual(m.SafeHeight - BarMargin, y + BarH, 0.01f, "the bar's bottom edge, from the top of the root");
        }

        [TestCaseSource(nameof(Cases))]
        public void PickDrawerRestsOnTheBottomOfTheRoot(int w, int h, int top, int bottom)
        {
            var m = Notched(w, h, top, bottom);
            float y = SafeLayout.DrawerY(m.SafeHeight, DrawerH);
            Assert.AreEqual(m.SafeHeight, y + DrawerH, 0.01f, "the drawer's bottom edge, from the top of the root");
        }
    }
}
