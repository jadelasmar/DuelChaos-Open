using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Every piece of the HUD (side panel, life chips, phase bar, gear button, menu, toast, log, surrender dialog) must lie inside the screen root on every
    // screen shape of CLAUDE.md. The HUD is built for real under a scratch root of the size the controller gives it; the test reads the rects it made.
    public class HudLayoutFitTests
    {
        private GameObject rootObject;
        private UiTheme previousTheme;
        private bool previousCompact;
        private float previousCanvasWidth;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            previousCompact = HudView.Compact;
            previousCanvasWidth = HudView.CanvasWidth;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            Assert.IsNotNull(Ui.Theme, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
        }

        [TearDown]
        public void TearDown()
        {
            Ui.Theme = previousTheme;
            HudView.Compact = previousCompact;
            HudView.CanvasWidth = previousCanvasWidth;
            if (rootObject != null) Object.DestroyImmediate(rootObject);
        }

        private RectTransform Build(int screenW, int screenH, bool compact, Rect? safeArea = null)
        {
            var metrics = ScreenMetrics.Of(screenW, screenH, safeArea ?? new Rect(0, 0, screenW, screenH), compact);
            HudView.Compact = compact;
            HudView.CanvasWidth = metrics.SafeWidth;
            rootObject = new GameObject("HudTestRoot", typeof(RectTransform));
            var root = (RectTransform)rootObject.transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(metrics.SafeWidth, metrics.SafeHeight);
            var hud = new HudView(root);
            hud.PlacePhaseBar(HudView.BoardWidthFor(metrics.SafeWidth));
            return root;
        }

        private static Rect InRoot(RectTransform root, RectTransform child)
        {
            var corners = new Vector3[4];
            child.GetWorldCorners(corners);
            var low = root.InverseTransformPoint(corners[0]);
            var high = root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        // The pieces that are placed by position (the ones that stretch over the whole root cannot stick out).
        private static IEnumerable<RectTransform> Placed(RectTransform root)
        {
            foreach (RectTransform child in root)
            {
                if (child.anchorMin == child.anchorMax) yield return child;
            }
        }

        // The HUD is the same in 1v1 and 2v2 at build time (the 2v2 turn chips live inside the banner), so there is no mode in the cases.
        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool compact in new[] { false, true })
                    yield return new TestCaseData(shape.w, shape.h, compact).SetName($"{shape.name}_{(compact ? "Compact" : "Desktop")}");
        }

        [TestCaseSource(nameof(Cases))]
        public void EveryHudPieceLiesInsideTheScreenRoot(int w, int h, bool compact)
        {
            var root = Build(w, h, compact);
            var area = root.rect;
            var outside = new List<string>();
            int placed = 0;
            foreach (var child in Placed(root))
            {
                placed++;
                var r = InRoot(root, child);
                if (r.xMin < area.xMin - 0.5f || r.xMax > area.xMax + 0.5f || r.yMin < area.yMin - 0.5f || r.yMax > area.yMax + 0.5f)
                    outside.Add($"{child.name} {r} outside {area}");
            }
            Assert.GreaterOrEqual(placed, 8, "the test must see the phase buttons, the gear button, the panel...");
            // The surrender dialog is a child of a full-screen dim layer.
            var confirm = root.Find("SurrenderConfirm");
            if (confirm != null)
            {
                var dialog = (RectTransform)confirm.Find("Dialog");
                var r = InRoot(root, dialog);
                if (r.xMin < area.xMin || r.xMax > area.xMax || r.yMin < area.yMin || r.yMax > area.yMax) outside.Add($"Dialog {r} outside {area}");
            }
            Assert.IsEmpty(outside, string.Join("\n", outside));
        }

        [Test]
        public void NotchedPhoneHudFitsTheSafeArea()
        {
            var root = Build(2532, 1170, true, BoardLayoutFitTests.NotchedPhoneSafeArea);
            var area = root.rect;
            var outside = new List<string>();
            foreach (var child in Placed(root))
            {
                var r = InRoot(root, child);
                if (r.xMin < area.xMin - 0.5f || r.xMax > area.xMax + 0.5f || r.yMin < area.yMin - 0.5f || r.yMax > area.yMax + 0.5f)
                    outside.Add($"{child.name} {r} outside {area}");
            }
            Assert.IsEmpty(outside, string.Join("\n", outside));
        }

        [TestCaseSource(nameof(Cases))]
        public void TheLeftColumnRunsTheWholeHeightOnDesktopAndOnAPhone(int w, int h, bool compact)
        {
            var root = Build(w, h, compact);
            var panel = (RectTransform)root.Find("LeftPanel");
            Assert.IsNotNull(panel);
            Assert.IsTrue(panel.gameObject.activeSelf, "the column is there on a phone too");
            Assert.AreEqual(root.rect.height, panel.rect.height, 0.5f, "the column is as tall as the screen root");
            Assert.AreEqual(HudView.LeftWidth, panel.rect.width, 0.5f);
        }
    }
}
