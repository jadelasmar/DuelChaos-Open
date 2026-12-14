using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // LayoutTuning: the shipped asset is the defaults; changing a value changes the layout; an extreme tuning (every field at the end of its Range) still
    // leaves everything inside the safe area, because the layout shrinks what does not fit.
    public class LayoutTuningTests
    {
        private LayoutTuning tuning;

        [SetUp] public void SetUp() { tuning = ScriptableObject.CreateInstance<LayoutTuning>(); }
        [TearDown] public void TearDown() { LayoutTuning.Override = null; UnityEngine.Object.DestroyImmediate(tuning); }

        // ---- the asset is the defaults ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheShippedAssetEqualsTheDefaults()
        {
            var asset = Resources.Load<LayoutTuning>(LayoutTuning.ResourceName);
            Assert.IsNotNull(asset, "Assets/Resources/LayoutTuning.asset (DuelChaos > Layout Tuning makes it)");
            Assert.AreEqual(JsonUtility.ToJson(tuning), JsonUtility.ToJson(asset), "the asset drifted from the defaults: use Reset on the group, or update the snapshot on purpose");
        }

        // ---- a change changes the layout -------------------------------------------------------------------------------------------------------------

        private static string Fingerprint(string caseName)
        {
            var rects = LayoutSnapshotTests.Capture(caseName);
            return string.Join(";", rects.Select(p => p.Key + p.Value));
        }

        private static IEnumerable<TestCaseData> Tweaks()
        {
            yield return new TestCaseData("PureLayouts_1920x1080", (Action<LayoutTuning>)(t => t.board.columnGap = 20)).SetName("board column gap");
            yield return new TestCaseData("PureLayouts_1920x1080", (Action<LayoutTuning>)(t => t.board.rowGap = 20)).SetName("board row gap");
            yield return new TestCaseData("PureLayouts_1920x1080", (Action<LayoutTuning>)(t => t.leftColumn.width = 340)).SetName("left column width moves the board");
            yield return new TestCaseData("PureLayouts_1920x1080", (Action<LayoutTuning>)(t => t.hand.viewerCardHeight = 180)).SetName("hand card height");
            yield return new TestCaseData("PureLayouts_1920x1080", (Action<LayoutTuning>)(t => t.topBar.phaseButtonHeight = 60)).SetName("phase button height");
            yield return new TestCaseData("PureLayouts_1280x720", (Action<LayoutTuning>)(t => t.deckBuilder.detailsWidth = 360)).SetName("deck builder preview width");
            yield return new TestCaseData("PureLayouts_1280x720", (Action<LayoutTuning>)(t => t.mainMenu.entryGap = 20)).SetName("main menu entry gap");
            yield return new TestCaseData("StartSettings_1920x1080", (Action<LayoutTuning>)(t => t.settings.rowHeight = 72)).SetName("settings row height");
            yield return new TestCaseData("LanLobbyDeckList_1920x1080", (Action<LayoutTuning>)(t => t.menus.buttonHeight = 80)).SetName("menu button height");
            yield return new TestCaseData("LanLobby_1920x1080", (Action<LayoutTuning>)(t => t.play.rowGap = 20)).SetName("play page row gap");
        }

        [TestCaseSource(nameof(Tweaks))]
        public void ChangingAValueChangesTheLayout(string caseName, Action<LayoutTuning> tweak)
        {
            string before = Fingerprint(caseName);
            tweak(tuning);
            LayoutTuning.Override = tuning;
            string after = Fingerprint(caseName);
            Assert.AreNotEqual(before, after);
        }

        // ---- an extreme tuning stays inside the screen -----------------------------------------------------------------------------------------------

        private static void SetEverything(LayoutTuning tuning, bool max)
        {
            foreach (var groupField in typeof(LayoutTuning).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var group = groupField.GetValue(tuning);
                if (group == null || !groupField.FieldType.IsDefined(typeof(SerializableAttribute), false)) continue;
                foreach (var field in groupField.FieldType.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    var range = field.GetCustomAttribute<UnityEngine.RangeAttribute>();
                    if (range == null || field.Name == "minZoneWidth" || field.Name == "maxZoneWidth") continue;   // (limits, not sizes: no screen holds a 200-wide zone ten times across)
                    float value = max ? range.max : range.min;
                    if (field.FieldType == typeof(int)) field.SetValue(group, (int)value);
                    else if (field.FieldType == typeof(float)) field.SetValue(group, value);
                }
            }
        }

        public static IEnumerable<TestCaseData> ExtremeCases()
        {
            foreach (var shape in LayoutSnapshotTests_Shapes)
                foreach (bool max in new[] { true, false })
                    yield return new TestCaseData(shape.w, shape.h, max).SetName($"{shape.name}_{(max ? "max" : "min")}");
        }

        private static readonly (string name, int w, int h)[] LayoutSnapshotTests_Shapes = BoardLayoutFitTests.Shapes;

        private static void AssertInside(string what, Rect rect, Rect area, List<string> problems)
        {
            const float tol = 0.5f;
            if (rect.xMin < area.xMin - tol || rect.yMin < area.yMin - tol || rect.xMax > area.xMax + tol || rect.yMax > area.yMax + tol)
                problems.Add($"{what} {rect} is outside {area}");
        }

        [TestCaseSource(nameof(ExtremeCases))]
        public void TheBoardStaysInsideTheSafeAreaAndZonesDoNotOverlap(int w, int h, bool max)
        {
            SetEverything(tuning, max);
            LayoutTuning.Override = tuning;
            var problems = new List<string>();
            var metrics = ScreenMetrics.Of(w, h, new Rect(0, 0, w, h), false);
            float width = metrics.FullWidth - HudView.LeftWidthFor(false);
            var area = new Rect(0, 0, width, metrics.Height);
            foreach (bool tag in new[] { false, true })
            {
                var layout = tag ? BoardLayout.TwoVsTwo(width, metrics.Height) : BoardLayout.OneVsOne(width, metrics.Height);
                var rects = new List<(string, Rect)>();
                foreach (var block in layout.Blocks)
                {
                    for (int i = 0; i < BoardLayout.ColumnsPerBlock; i++)
                    {
                        rects.Add(($"monster{i}", new Rect(block.Monster[i], layout.ZoneSize)));
                        rects.Add(($"spell{i}", new Rect(block.SpellTrap[i], layout.ZoneSize)));
                    }
                    // The drawn slot is PileSlotSize (the FZ slot's width), centred in the wider column: ChipSize.x is only the column width.
                    foreach (var corner in new[] { block.Deck, block.Grave, block.Extra, block.Banished }) rects.Add(("chip", new Rect(corner, layout.PileSlotSize)));
                    rects.Add(("field slot", new Rect(block.Field.Value, layout.FieldSize)));
                }
                string mode = tag ? "2v2" : "1v1";
                foreach (var (label, rect) in rects) AssertInside($"{mode} {label}", rect, area, problems);
                for (int a = 0; a < rects.Count; a++)
                    for (int b = a + 1; b < rects.Count; b++)
                    {
                        var overlap = rects[a].Item2; var other = rects[b].Item2;
                        float ox = Mathf.Min(overlap.xMax, other.xMax) - Mathf.Max(overlap.xMin, other.xMin);
                        float oy = Mathf.Min(overlap.yMax, other.yMax) - Mathf.Max(overlap.yMin, other.yMin);
                        if (ox > 0.5f && oy > 0.5f) problems.Add($"{mode} {rects[a].Item1} overlaps {rects[b].Item1} ({ox:0.#} x {oy:0.#})");
                    }
            }
            Assert.IsEmpty(problems, $"{problems.Count}: " + string.Join(" | ", problems.Take(6)));
        }

        [TestCaseSource(nameof(ExtremeCases))]
        public void TheMenuAndTheDeckBuilderStayInsideTheScreen(int w, int h, bool max)
        {
            SetEverything(tuning, max);
            LayoutTuning.Override = tuning;
            var problems = new List<string>();
            var screen = new Rect(0, 0, w, h);
            var start = StartScreenLayout.Make(w, h, 4, 4, (word, size) => word.Length * size * 0.55f, UiTheme.MinTextSize);
            for (int i = 0; i < start.Entries.Length; i++) AssertInside($"entry {i}", start.Entries[i], screen, problems);
            if (start.Table.width > 0) AssertInside("table", start.Table, screen, problems);
            var builder = DeckBuilderLayout.Make(w, h, true);
            AssertInside("top bar", builder.TopBar, screen, problems);
            AssertInside("deck panel", builder.DeckPanel, screen, problems);
            AssertInside("details panel", builder.DetailsPanel, screen, problems);
            Assert.GreaterOrEqual(builder.DetailsPanel.xMin, builder.DeckPanel.xMax - 0.5f, "the panels overlap");
            Assert.IsEmpty(problems, $"{problems.Count}: " + string.Join(" | ", problems.Take(6)));
        }

        private static readonly string[] Columns =
            { "LanLobbyRoom", "OnlineSettings", "OnlineEnd", "EndScreen" };

        public static IEnumerable<TestCaseData> ColumnCases()
        {
            foreach (var name in Columns)
                foreach (var shape in new[] { BoardLayoutFitTests.Shapes[3], BoardLayoutFitTests.Shapes[4] })   // the two smallest screens
                    foreach (bool max in new[] { true, false })
                        yield return new TestCaseData(name, shape.w, shape.h, max).SetName($"{name}_{shape.name}_{(max ? "max" : "min")}");
        }

        [TestCaseSource(nameof(ColumnCases))]
        public void AMenuColumnStaysInsideTheScreen(string screenName, int w, int h, bool max)
        {
            SetEverything(tuning, max);
            LayoutTuning.Override = tuning;
            var open = ScreenCoverageTests.All.First(a => a.name == screenName).open;
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, false))
            {
                var boxes = open(screens);
                foreach (var rect in screens.Screen.GetComponentsInChildren<RectTransform>(true)) PrimeTween.Tween.CompleteAll(rect);   // (a screen slides in)
                foreach (var group in screens.Screen.GetComponentsInChildren<CanvasGroup>(true)) PrimeTween.Tween.CompleteAll(group);
                Canvas.ForceUpdateCanvases();
                var area = screens.Screen.rect;
                area = new Rect(-area.width / 2, -area.height / 2, area.width, area.height);
                var problems = new List<string>();
                foreach (var box in boxes) AssertInside(box.name, screens.Rig.InRoot(box), area, problems);
                Assert.IsEmpty(problems, string.Join(" | ", problems));
            }
        }
    }
}
