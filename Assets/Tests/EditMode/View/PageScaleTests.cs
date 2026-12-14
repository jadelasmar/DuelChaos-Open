using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The page scale of the menu pages (2026-11-17): a page with room grows as a whole and never leaves the safe area; a page without room stays at 1.
    public class PageScaleTests
    {
        private static readonly (string name, int w, int h)[] Shapes =
            BoardLayoutFitTests.Shapes.Concat(new[] { ("390x844", 390, 844), ("360x640", 360, 640) }).ToArray();

        [TestCase(1000, 1000, 100, 100, 1.35f, 1f, ExpectedResult = 1.35f)]   // room: capped at the maximum
        [TestCase(1000, 120, 100, 100, 1.35f, 1f, ExpectedResult = 1.2f)]     // the height decides
        [TestCase(110, 1000, 100, 100, 1.35f, 1f, ExpectedResult = 1.1f)]     // the width decides
        [TestCase(1000, 50, 100, 100, 1.35f, 1f, ExpectedResult = 1f)]        // no room: a scrolling page never shrinks
        [TestCase(1000, 50, 100, 100, 1.35f, 0f, ExpectedResult = 0.5f)]      // a column that must fit does
        [TestCase(1000, 1000, 0, 0, 1.35f, 1f, ExpectedResult = 1f)]          // nothing to fit
        public float Fit(float availW, float availH, float w, float h, float max, float floor) => PageScale.Fit(availW, availH, w, h, max, floor);

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var shape in Shapes)
                foreach (bool compact in new[] { true, false })
                    yield return new TestCaseData(shape.w, shape.h, compact).SetName($"{shape.name}_{(compact ? "Compact" : "Desktop")}");
        }

        private static bool Inside(Rect inner, Rect outer) =>
            inner.xMin >= outer.xMin - 0.5f && inner.xMax <= outer.xMax + 0.5f && inner.yMin >= outer.yMin - 0.5f && inner.yMax <= outer.yMax + 0.5f;

        // Every card, control and text of the Play page lies inside the safe area (the cards also inside the scroll viewport when the page is scaled up).
        [TestCaseSource(nameof(Cases))]
        public void ThePlayPageStaysInsideTheSafeArea(int w, int h, bool compact)
        {
            foreach (bool online in new[] { false, true })
                using (var screens = new ScreenCoverageTests.Screens(w, h, false, compact))
                {
                    LanLobbyView.OnlineTabOpen = online;
                    try { new LanLobbyView(screens.Screen, _ => { }); }
                    finally { LanLobbyView.OnlineTabOpen = false; LanDiscovery.StopListener(); }
                    var menu = screens.Named("LanMenu");
                    Tween.CompleteAll(menu);
                    var safe = screens.Rig.Root.rect;
                    var content = screens.Named("Content");
                    float scale = content.lossyScale.x / screens.Rig.Root.lossyScale.x;
                    Assert.LessOrEqual(scale, LayoutTuning.Current.play.pageScaleMax + 0.001f);
                    Assert.GreaterOrEqual(scale, 1f - 0.001f);
                    var viewport = screens.Rig.InRoot((RectTransform)content.parent);
                    foreach (var card in new[] { "HostCard", "JoinCard" })
                    {
                        var rect = screens.Rig.InRoot(screens.Named(card));
                        Assert.IsTrue(rect.xMin >= viewport.xMin - 0.5f && rect.xMax <= viewport.xMax + 0.5f, $"{card} {rect} leaves the viewport {viewport} ({online})");
                        if (scale > 1.001f) Assert.IsTrue(rect.yMin >= viewport.yMin - 0.5f && rect.yMax <= viewport.yMax + 0.5f, $"{card} {rect} leaves the viewport {viewport} ({online})");
                        Assert.IsTrue(Inside(rect, safe), $"{card} {rect} is outside the safe area {safe}");
                    }
                    foreach (var button in menu.GetComponentsInChildren<Button>(false))
                        Assert.IsTrue(Inside(screens.Rig.InRoot((RectTransform)button.transform), safe) || button.GetComponentInParent<RectMask2D>() != null, $"{button.name} is outside the safe area");
                }
        }

        // Settings: the rail and the page grow together, the page never starts to scroll because of it, and every rail button stays inside the safe area.
        [TestCaseSource(nameof(Cases))]
        public void SettingsStaysInsideTheSafeArea(int w, int h, bool compact)
        {
            using (new SettingsGuard())
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                var settings = new SettingsScreen(screens.Screen, 3, () => { });
                Tween.CompleteAll(settings.Root);
                var safe = screens.Rig.Root.rect;
                var viewport = screens.Rig.InRoot(screens.Named("Scroll"));
                for (int i = 0; i < SettingsScreen.Categories.Length; i++)
                {
                    var rail = screens.Rig.InRoot(settings.Rail(i));
                    Assert.IsTrue(Inside(rail, safe), $"rail button {i} {rail} is outside the safe area {safe}");
                    var page = settings.Page(i);
                    float scale = page.lossyScale.x / screens.Rig.Root.lossyScale.x;
                    Assert.LessOrEqual(scale, LayoutTuning.Current.settings.pageScaleMax + 0.001f);
                    if (scale > 1.001f)
                    {
                        settings.Select(i);
                        var rect = screens.Rig.InRoot(page);
                        Assert.IsTrue(Inside(Rect.MinMaxRect(rect.xMin, Mathf.Max(rect.yMin, viewport.yMin), rect.xMax, rect.yMax), viewport) && rect.yMin >= viewport.yMin - 0.5f,
                            $"page {i} {rect} does not fit the viewport {viewport} at scale {scale:0.##}");
                    }
                }
            }
        }

        // The column pages (deck pick, room): the glass panel is inside the safe area, grown or shrunk.
        [TestCase("LanLobbyRoom"), TestCase("OnlineEnd")]
        public void AColumnPageStaysInsideTheSafeArea(string screen)
        {
            foreach (var (name, w, h) in Shapes)
                using (var screens = new ScreenCoverageTests.Screens(w, h, false, false))
                {
                    var boxes = ScreenCoverageTests.All.First(a => a.name == screen).open(screens);
                    foreach (var box in boxes) Tween.CompleteAll(box);
                    var safe = screens.Rig.Root.rect;
                    foreach (var box in boxes)
                    {
                        var rect = screens.Rig.InRoot(box);
                        Assert.IsTrue(Inside(rect, safe), $"{screen} {name}: {box.name} {rect} is outside the safe area {safe}");
                    }
                }
        }
    }
}
