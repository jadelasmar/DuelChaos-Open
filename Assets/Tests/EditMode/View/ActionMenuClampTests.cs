using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The action menu is a popup of up to four 48-unit buttons next to a card; it must lie inside the Screen root, which is the safe area.
    public class ActionMenuClampTests
    {
        private static readonly Vector2 Centred = new Vector2(0.5f, 0.5f), HeldAtRightEdge = new Vector2(1, 0.5f), HeldAtLeftEdge = new Vector2(0, 0.5f);

        public static IEnumerable<TestCaseData> Shapes()
        {
            foreach (var (w, h, top, bottom) in new[] { (2400, 1080, 0, 58), (1920, 1080, 40, 58), (1024, 768, 0, 0) })
                yield return new TestCaseData(w, h, top, bottom).SetName($"{w}x{h}_top{top}_bottom{bottom}");
        }

        private static Rect RootOf(int w, int h, int top, int bottom)
        {
            var m = ScreenMetrics.Of(w, h, Rect.MinMaxRect(0, bottom, w, h - top), true);
            return new Rect(-m.SafeWidth / 2, -m.SafeHeight / 2, m.SafeWidth, m.SafeHeight);
        }

        private static Rect Placed(Vector2 at, Vector2 size, Vector2 pivot, Rect area)
        {
            var p = SafeLayout.KeepInside(area, at, size, pivot);
            return new Rect(p.x - size.x * pivot.x, p.y - size.y * pivot.y, size.x, size.y);
        }

        private static void AssertInside(Rect menu, Rect area) =>
            Assert.IsTrue(menu.xMin >= area.xMin - 0.01f && menu.xMax <= area.xMax + 0.01f && menu.yMin >= area.yMin - 0.01f && menu.yMax <= area.yMax + 0.01f,
                          $"menu {menu} outside {area}");

        [TestCaseSource(nameof(Shapes))]
        public void AMenuOnAHandCardNearTheBottomEdgeIsPulledUp(int w, int h, int top, int bottom)
        {
            var area = RootOf(w, h, top, bottom);
            var size = new Vector2(200, 16 + 4 * 54 - 6);
            AssertInside(Placed(new Vector2(0, area.yMin + 35), size, Centred, area), area);   // the resting hand card is about 35 units above the bottom
        }

        [TestCaseSource(nameof(Shapes))]
        public void AMenuBesideACardAtTheLeftEdgeIsPushedRight(int w, int h, int top, int bottom)
        {
            var area = RootOf(w, h, top, bottom);
            var size = new Vector2(200, 226);
            AssertInside(Placed(new Vector2(area.xMin + 40, 0), size, HeldAtRightEdge, area), area);   // "to the left of the card" with no room on the left
        }

        [TestCaseSource(nameof(Shapes))]
        public void AMenuAtTheTopRightIsPulledIn(int w, int h, int top, int bottom)
        {
            var area = RootOf(w, h, top, bottom);
            var size = new Vector2(200, 118);
            AssertInside(Placed(new Vector2(area.xMax - 20, area.yMax - 10), size, HeldAtLeftEdge, area), area);
        }

        [Test]
        public void AMenuThatAlreadyFitsDoesNotMove()
        {
            var area = RootOf(1920, 1080, 0, 0);
            var at = new Vector2(100, 50);
            Assert.AreEqual(at, SafeLayout.KeepInside(area, at, new Vector2(200, 118), Centred));
        }
    }
}
