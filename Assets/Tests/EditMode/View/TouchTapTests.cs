using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DuelChaos.View.Tests
{
    // A tap with a sliding finger is still a tap. On touch the drag threshold is 2 mm (LayoutTuning.touch.dragMillimetres, TouchSlop): a finger that slides
    // 1.5 mm must not start a drag. A drag can only start where something up the hierarchy handles drags (a ScrollRect, a Slider); the cards of a hand, the
    // cards and Field slots of the board and the card prefab have no such parent, so for them no threshold matters at all.
    public class TouchTapTests
    {
        private const float SlideMillimetres = 1.5f;

        [TestCase(160f), TestCase(320f), TestCase(420f), TestCase(480f), TestCase(560f)]
        public void ASlideUnderTwoMillimetresIsUnderTheThreshold(float dpi)
        {
            int pixels = TouchSlop.Pixels(true, dpi, 10);
            float slidePixels = SlideMillimetres / 25.4f * dpi;
            Assert.Greater(pixels, slidePixels, $"{SlideMillimetres} mm is {slidePixels:0.#} px at {dpi} dpi, the threshold is {pixels}");
            Assert.GreaterOrEqual(pixels, 10, "never under the scene's own threshold");
        }

        [Test]
        public void AMouseKeepsTheScenesThreshold() => Assert.AreEqual(10, TouchSlop.Pixels(false, 480, 10));

        [Test]
        public void TheThresholdFollowsTheTuning()
        {
            var tuning = ScriptableObject.CreateInstance<LayoutTuning>();
            try
            {
                tuning.touch.dragMillimetres = 4;
                LayoutTuning.Override = tuning;
                Assert.AreEqual(Mathf.RoundToInt(4 / 25.4f * 420), TouchSlop.Pixels(true, 420, 10));
            }
            finally { LayoutTuning.Override = null; Object.DestroyImmediate(tuning); }
        }

        [TestCase(1280, 720), TestCase(1920, 1080), TestCase(2400, 1080)]
        public void NothingOnTheBoardCanBeDraggedSoATapNeverBecomesADrag(int w, int h)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, true))
            {
                var prefabDrags = screens.Prefab.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b is IDragHandler || b is IBeginDragHandler).ToList();
                Assert.IsEmpty(prefabDrags, "the card prefab handles drags");
                Assert.IsFalse(typeof(IDragHandler).IsAssignableFrom(typeof(Clickable)) || typeof(IBeginDragHandler).IsAssignableFrom(typeof(Clickable)), "Clickable handles drags");

                var metrics = screens.Rig.Metrics;
                new BoardView(screens.Screen, screens.Prefab, HudView.LeftWidth, HudView.BoardWidthFor(metrics.SafeWidth), metrics.SafeHeight);
                Assert.Greater(screens.Screen.GetComponentsInChildren<Clickable>(true).Length, 0, "the board has tap targets (zones, Field slots)");
                // (the Settings sliders and a ScrollRect are drag handlers by purpose; the board and its hands have none)
                var onBoard = screens.Screen.GetComponentsInChildren<Clickable>(true).Where(c => c.GetComponentsInParent<MonoBehaviour>(true).Any(b => b is IDragHandler || b is IBeginDragHandler)).Select(c => c.name).Distinct().ToList();
                Assert.IsEmpty(onBoard, "a tap target on the board sits inside something that handles drags: " + string.Join(", ", onBoard));
            }
        }
    }
}
