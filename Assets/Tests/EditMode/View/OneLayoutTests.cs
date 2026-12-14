using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PrimeTween;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Compact (touch) changes no rect (Jad, 2026-11-16), and since 2026-11-17 a desktop has only its own reference, left column, life plates and wide card viewer
    // (LayoutTuning.desktop): with those four set to the Compact numbers, the rectangle of every visible object of every screen is the same whether or not the screen
    // is Compact. Compact may change hit areas (raycast padding, not rects), hover, the keyboard, the effects budget and keep-awake; the objects that are
    // only on one side of that line are listed in OnlyOnTouch / OnlyWithAMouse, and nothing else may differ.
    public class OneLayoutTests
    {
        // The settings row that is a phone's (keep the screen awake) and the one that is a desktop's (window mode): the same place in the same page.
        private static readonly string[] OnlyOnTouch = { "Set_KeepAwake" };
        private static readonly string[] OnlyWithAMouse = { "Set_Fullscreen" };

        // Not layout differences: the card action menu has taller rows on touch (64 units instead of 48, a tap size), and the rows of the deck list are a pool of
        // rows bound to whichever entries the saved deck of that run has (what is bound is not a layout).
        private static readonly string[] Excluded = { "ActionMenu#", "DeckListContent#" };

        internal static Dictionary<string, Rect> Collect(ScreenCoverageTests.Screens screens, System.Func<ScreenCoverageTests.Screens, RectTransform[]> open)
        {
            var boxes = open(screens);
            foreach (var rect in screens.Screen.GetComponentsInChildren<RectTransform>(true)) Tween.CompleteAll(rect);
            foreach (var group in screens.Screen.GetComponentsInChildren<CanvasGroup>(true)) Tween.CompleteAll(group);
            Canvas.ForceUpdateCanvases();
            var result = new Dictionary<string, Rect>();
            foreach (var rect in screens.Screen.GetComponentsInChildren<RectTransform>(false))
            {
                string path = Path(rect, screens.Screen);
                if (!result.ContainsKey(path)) result[path] = screens.Rig.InRoot(rect);
            }
            return result;
        }

        private static string Path(RectTransform rect, Transform root)
        {
            var parts = new List<string>();
            for (Transform t = rect; t != null && t != root; t = t.parent) parts.Add(t.name + "#" + t.GetSiblingIndex());
            parts.Reverse();
            return string.Join("/", parts);
        }

        // A tuning whose desktop group has the Compact numbers: the same reference, column width, plates, turn box, gaps, digits and viewer lines.
        internal static LayoutTuning CompactNumbersForADesktop()
        {
            var tuning = ScriptableObject.CreateInstance<LayoutTuning>();
            tuning.desktop.referenceWidth = ScreenMetrics.ReferenceWidth;
            tuning.desktop.referenceHeight = ScreenMetrics.ReferenceHeight;
            tuning.desktop.leftColumnWidth = tuning.leftColumn.width;
            tuning.desktop.plateHeight = tuning.touch.plateHeight;
            tuning.desktop.viewerMinLines = tuning.touch.viewerMinLines;
            tuning.leftColumn.turnBoxHeight = tuning.touch.turnBoxHeight;
            tuning.leftColumn.lpDigitSize = tuning.touch.lpDigitSize;
            tuning.leftColumn.plateTop = tuning.leftColumn.plateBottom = tuning.leftColumn.turnBoxGap = tuning.leftColumn.viewerGap = tuning.touch.columnGap;
            return tuning;
        }

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var (name, _) in ScreenCoverageTests.All)
                foreach (var shape in BoardLayoutFitTests.Shapes)
                    yield return new TestCaseData(name, shape.w, shape.h).SetName($"{name}_{shape.name}");
        }

        [TestCaseSource(nameof(Cases))]
        public void EveryVisibleRectIsTheSameWithTouchOnAndOffAtTheSameReference(string screen, int w, int h)
        {
            var open = ScreenCoverageTests.All.First(a => a.name == screen).open;
            Dictionary<string, Rect> mouse, touch;
            var tuning = CompactNumbersForADesktop();
            try
            {
                LayoutTuning.Override = tuning;
                using (var screens = new ScreenCoverageTests.Screens(w, h, false, false)) mouse = Collect(screens, open);
                using (var screens = new ScreenCoverageTests.Screens(w, h, false, true)) touch = Collect(screens, open);
            }
            finally { LayoutTuning.Override = null; Object.DestroyImmediate(tuning); }

            var differences = new List<string>();
            foreach (var pair in mouse)
            {
                if (Excluded.Any(n => pair.Key.Contains(n))) continue;
                if (OnlyWithAMouse.Any(n => pair.Key.Contains(n + "#")) || OnlyOnTouch.Any(n => pair.Key.Contains(n + "#"))) continue;
                if (!touch.TryGetValue(pair.Key, out var other)) { differences.Add($"{pair.Key} is only with a mouse"); continue; }
                if (Mathf.Abs(pair.Value.x - other.x) > 0.5f || Mathf.Abs(pair.Value.y - other.y) > 0.5f
                    || Mathf.Abs(pair.Value.width - other.width) > 0.5f || Mathf.Abs(pair.Value.height - other.height) > 0.5f)
                    differences.Add($"{pair.Key}: mouse {pair.Value} touch {other}");
            }
            foreach (var key in touch.Keys)
                if (!mouse.ContainsKey(key) && !Excluded.Any(n => key.Contains(n)) && !OnlyOnTouch.Any(n => key.Contains(n + "#")) && !OnlyWithAMouse.Any(n => key.Contains(n + "#"))) differences.Add($"{key} is only on touch");
            Assert.IsEmpty(differences, $"{differences.Count} differences: " + string.Join(" | ", differences.Take(5)));
        }
    }
}
