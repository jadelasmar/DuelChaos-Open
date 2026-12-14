using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Phase 2b, step 2 part A: the HUD of a phone (Compact, reference 1280 x 720). The pieces are smaller and in other places than the desktop's: a
    // smaller gear and life plates (the plates lie under the strip of the opponents' hands), a phase bar of two rows of three buttons with room for their
    // 18-unit labels, and pile chips whose text is wrapped onto two lines.
    public class CompactHudTests
    {
        private UiTheme previousTheme;
        private bool previousCompact;
        private float previousCanvasWidth;
        private GameObject rootObject;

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

        private static Rect NotchOf(int w, int h) => Rect.MinMaxRect(60, 40, w - 60, h - 20);

        public static IEnumerable<TestCaseData> Cases(bool compact)
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool notch in new[] { false, true })
                    yield return new TestCaseData(shape.w, shape.h, notch, compact).SetName($"{shape.name}_{(notch ? "Notch" : "NoNotch")}_{(compact ? "Compact" : "Desktop")}");
        }

        public static IEnumerable<TestCaseData> CompactCases() => Cases(true);
        public static IEnumerable<TestCaseData> DesktopCases() => Cases(false);

        private HudView Build(int w, int h, bool notch, bool compact, out RectTransform root, out ScreenMetrics metrics)
        {
            metrics = ScreenMetrics.Of(w, h, notch ? NotchOf(w, h) : new Rect(0, 0, w, h), compact);
            HudView.Compact = compact;
            HudView.CanvasWidth = metrics.SafeWidth;
            rootObject = new GameObject("HudRoot", typeof(RectTransform));
            root = (RectTransform)rootObject.transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(metrics.SafeWidth, metrics.SafeHeight);
            var hud = new HudView(root);
            hud.PlacePhaseBar(HudView.BoardWidthFor(metrics.SafeWidth));
            return hud;
        }

        private static Rect InRoot(RectTransform root, RectTransform child)
        {
            var corners = new Vector3[4];
            child.GetWorldCorners(corners);
            var low = root.InverseTransformPoint(corners[0]);
            var high = root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        // ---- no piece of the HUD lies over another ----

        private void AssertHudPiecesDoNotOverlap(int w, int h, bool notch, bool compact)
        {
            Build(w, h, notch, compact, out var root, out _);
            var pieces = new List<(string name, Rect rect)>();
            foreach (RectTransform child in root)
                if (child.anchorMin == child.anchorMax && child.gameObject.activeSelf) pieces.Add((child.name, InRoot(root, child)));
            Assert.GreaterOrEqual(pieces.Count, 8);
            var problems = new List<string>();
            for (int a = 0; a < pieces.Count; a++)
                for (int b = a + 1; b < pieces.Count; b++)
                {
                    float across = Mathf.Min(pieces[a].rect.xMax, pieces[b].rect.xMax) - Mathf.Max(pieces[a].rect.xMin, pieces[b].rect.xMin);
                    float down = Mathf.Min(pieces[a].rect.yMax, pieces[b].rect.yMax) - Mathf.Max(pieces[a].rect.yMin, pieces[b].rect.yMin);
                    if (across > 0.5f && down > 0.5f) problems.Add($"{pieces[a].name} {pieces[a].rect} covers {pieces[b].name} {pieces[b].rect} by {across:0} x {down:0}");
                }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [TestCaseSource(nameof(CompactCases))]
        [Category("HudPiecesPhone")]
        public void OnAPhoneNoHudPieceCoversAnother(int w, int h, bool notch, bool compact) => AssertHudPiecesDoNotOverlap(w, h, notch, compact);

        [TestCaseSource(nameof(DesktopCases))]
        [Category("HudPiecesDesktop")]
        public void OnADesktopNoHudPieceCoversAnother(int w, int h, bool notch, bool compact) => AssertHudPiecesDoNotOverlap(w, h, notch, compact);

        // ---- the gear and the life plates ----

        [TestCaseSource(nameof(CompactCases))]
        [Category("HudGear")]
        public void TheGearButtonOnAPhoneIsSmallButNotUnderFortyUnits(int w, int h, bool notch, bool compact)
        {
            var hud = Build(w, h, notch, compact, out var root, out _);
            var gear = InRoot(root, (RectTransform)hud.GearButton.transform);
            Assert.GreaterOrEqual(Mathf.Min(gear.width, gear.height), 40f, "a tap target");
            Assert.LessOrEqual(gear.width, 40f, "smaller than the desktop's 48");
        }

        [TestCaseSource(nameof(CompactCases))]
        [Category("HudPlates")]
        public void TheLifePlatesOnAPhoneStandInTheLeftColumnAtTheTopAndTheBottom(int w, int h, bool notch, bool compact)
        {
            Build(w, h, notch, compact, out var root, out _);
            var plate = root.GetComponentsInChildren<RectTransform>(true).Where(c => c.name == "Life").Select(c => InRoot(root, c)).ToList();
            Assert.AreEqual(2, plate.Count);
            foreach (var rect in plate)
            {
                Assert.GreaterOrEqual(rect.xMin, root.rect.xMin - 0.01f);
                Assert.LessOrEqual(rect.xMax, root.rect.xMin + HudView.LeftWidth + 0.01f, "inside the column the board keeps free");
            }
            Assert.AreEqual(root.rect.yMax - LayoutTuning.Current.touch.columnGap, plate.Max(r => r.yMax), 0.01f, "the opponent's plate at the top of the column");
            Assert.AreEqual(root.rect.yMin + LayoutTuning.Current.touch.columnGap, plate.Min(r => r.yMin), 0.01f, "yours at the bottom");
        }

        // ---- the phase bar ----

        [Test]
        [Category("HudBarSize")]
        public void ABarIsOneRowOfSixButtonsOnADesktopAndOnAPhone()
        {
            var bar = LayoutTuning.Current.topBar;
            Assert.AreEqual(6 * bar.phaseButtonWidth + 5 * bar.phaseGap, HudView.PhaseBarWidth, 0.01f, "a phone row is the desktop's: 6 buttons and five gaps");
            Assert.AreEqual(bar.phaseButtonHeight, HudView.PhaseBarHeight, 0.01f);
            Assert.GreaterOrEqual(Mathf.Min(bar.phaseButtonWidth, bar.phaseButtonHeight), 48f, "a tap target");
        }

        [TestCaseSource(nameof(CompactCases))]
        [Category("HudBarRows")]
        public void OnAPhoneTheButtonsStandInOneRowAtTheTopCentreOfTheBoardLikeTheDesktops(int w, int h, bool notch, bool compact)
        {
            var hud = Build(w, h, notch, compact, out var root, out var metrics);
            var rects = hud.PhaseButtons.Select(b => InRoot(root, (RectTransform)b.transform)).ToArray();
            foreach (var rect in rects) Assert.AreEqual(rects[0].yMax, rect.yMax, 0.01f, "one row");
            for (int i = 1; i < rects.Length; i++) Assert.Greater(rects[i].xMin, rects[i - 1].xMax, "in order, left to right, with a gap");
            float left = rects.Min(r => r.xMin), right = rects.Max(r => r.xMax);
            Assert.AreEqual(HudView.PhaseBarWidth, right - left, 0.01f);
            float boardLeft = root.rect.xMin + HudView.LeftWidth, boardRight = root.rect.xMax;
            Assert.AreEqual((boardLeft + boardRight) / 2, (left + right) / 2, 0.01f, "centred on the board, right of the left column");
            Assert.AreEqual(root.rect.yMax - HudView.PhaseBarY, rects[0].yMax, 0.01f, "at the top edge, between the two Field slots");
            foreach (var rect in rects) Assert.GreaterOrEqual(Mathf.Min(rect.width, rect.height), 48f);
        }

        [TestCaseSource(nameof(CompactCases))]
        [Category("HudLabels")]
        public void EveryPhaseLabelOnAPhoneFitsItsButtonAndNoTwoLabelsOverlap(int w, int h, bool notch, bool compact)
        {
            var hud = Build(w, h, notch, compact, out var root, out _);
            var problems = new List<string>();
            foreach (var button in hud.PhaseButtons)
            {
                var buttonRect = InRoot(root, (RectTransform)button.transform);
                var labels = button.GetComponentsInChildren<TextMeshProUGUI>(true).Where(t => t.name == "Abbr" && t.gameObject.activeInHierarchy).ToList();
                Assert.AreEqual(1, labels.Count, button.name + ": a phone's button shows its abbreviation only");
                foreach (var label in labels)
                {
                    float wide = label.GetPreferredValues(label.text).x;
                    if (wide > buttonRect.width - 4) problems.Add($"{button.name}.{label.name} '{label.text}' needs {wide:0} of {buttonRect.width - 4:0}");
                    if (label.fontSize < UiTheme.MinTextSize) problems.Add($"{button.name}.{label.name} is {label.fontSize}");
                    var rect = InRoot(root, label.rectTransform);
                    if (rect.xMin < buttonRect.xMin - 0.01f || rect.xMax > buttonRect.xMax + 0.01f || rect.yMin < buttonRect.yMin - 0.01f || rect.yMax > buttonRect.yMax + 0.01f)
                        problems.Add($"{button.name}.{label.name} box {rect} sticks out of {buttonRect}");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        [Category("HudLook")]
        public void TheCurrentPhaseIsAFilledBlockWithAGlowAndEveryOtherPhaseIsNot()
        {
            var accent = Ui.Theme.focus;
            var current = HudView.PhaseLook(true, false, false, false, true, Ui.Theme, accent);
            var legal = HudView.PhaseLook(false, true, false, false, true, Ui.Theme, accent);
            var ahead = HudView.PhaseLook(false, false, false, false, true, Ui.Theme, accent);
            var past = HudView.PhaseLook(false, false, true, false, true, Ui.Theme, accent);
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(accent), ColorUtility.ToHtmlStringRGB(current.Fill), "filled with the accent");
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(Ui.Theme.bg), ColorUtility.ToHtmlStringRGB(current.Label), "dark label on the block");
            Assert.GreaterOrEqual(current.Glow, 0.45f, "a glow on a phone, where the block is small");
            foreach (var other in new[] { legal, ahead, past })
            {
                Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(current.Fill), ColorUtility.ToHtmlStringRGB(other.Fill));
                Assert.AreEqual(0f, other.Glow);
            }
            Assert.IsTrue(ahead.Dashed, "ahead of us but not allowed: dashed");
            Assert.IsFalse(legal.Dashed);
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(accent), ColorUtility.ToHtmlStringRGB(legal.Edge), "a legal phase is outlined in the accent");
        }

        // ---- the board and the hand ----

        [TestCase(2400, 1080, false)]
        [TestCase(2400, 1080, true)]
        [TestCase(1920, 1080, false)]
        [TestCase(1920, 1080, true)]
        [Category("PhoneBoard")]
        public void APhoneBoardIsTheDesktopBoardWithAPeekHandOfSmallCards(int w, int h, bool tag)
        {
            var metrics = ScreenMetrics.Of(w, h, new Rect(0, 0, w, h), true);
            var layout = tag ? BoardLayout.TwoVsTwo(metrics.FullWidth, metrics.Height) : BoardLayout.OneVsOne(metrics.FullWidth, metrics.Height);
            Assert.GreaterOrEqual(layout.ChipTapHeight, 48f, "a chip is a tap target (it is drawn smaller; touch pads its hit area)");
            Assert.Less(layout.ChipSize.y, 48f, "a chip is drawn shorter than a tap (Jad 2026-11-22: a narrow two-line box)");
            Assert.GreaterOrEqual(layout.ChipTapWidth, 48f, "the narrow chip still takes a full tap");
            Assert.GreaterOrEqual(layout.ZoneWidth, 60f, "a zone is wide enough to read");
            var hand = layout.ViewerHand;
            Assert.LessOrEqual(hand.CardWidth, 96f);
            Assert.AreEqual(layout.Height, hand.RestCentreY, 0.01f, "half of the card is below the bottom edge");
            if (tag) Assert.AreEqual(hand.CardWidth, layout.MateHand.CardWidth, 0.01f, "the two hands are alike");
        }

        // ---- the pile chips ----

        [TestCase(1, 0)]
        [TestCase(1, 47)]
        [TestCase(1, 120)]
        [Category("HudWrap")]
        public void AChipHoldsItsWordOverItsNumberOnTwoShortLines(int kind, int count)
        {
            string letters = kind == 1 ? "DK" : "GY";
            Assert.AreEqual($"{letters}\n{count}",BoardView.ChipText(letters, count));
        }

        [TestCaseSource(nameof(PileChipCases))]
        [Category("HudChipFit")]
        public void ThePileChipTextOnAPhoneFitsItsChip(int w, int h, bool tag)
        {
            var metrics = ScreenMetrics.Of(w, h, new Rect(0, 0, w, h), true);
            var layout = tag ? BoardLayout.TwoVsTwo(metrics.FullWidth, metrics.Height) : BoardLayout.OneVsOne(metrics.FullWidth, metrics.Height);
            var holder = new GameObject("Probe", typeof(RectTransform));
            rootObject = holder;
            var probe = Ui.Text(holder.transform, "Probe", "", BoardView.ChipFontSize, Color.white, Ui.Theme.bodyBold, TextAlignmentOptions.Center);
            probe.textWrappingMode = TextWrappingModes.NoWrap;
            var problems = new List<string>();
            foreach (var (word, most) in new[] { ("DK", 60), ("EX", 15), ("GY", 99), ("BN", 99) })   // (the biggest counts a duel reaches)
            {
                var size = probe.GetPreferredValues(BoardView.ChipText(word, most));   // (one line: "DK 60")
                if (size.x > layout.ChipSize.x - BoardView.ChipPadding) problems.Add($"{word}: needs {size.x:0} of {layout.ChipSize.x - BoardView.ChipPadding:0} wide");
                if (size.y > layout.ChipSize.y) problems.Add($"{word}: needs {size.y:0} of {layout.ChipSize.y:0} high");
            }
            Assert.IsEmpty(problems, $"chip {layout.ChipSize}: " + string.Join("; ", problems));
        }

        public static IEnumerable<TestCaseData> PileChipCases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool tag in new[] { false, true })
                    yield return new TestCaseData(shape.w, shape.h, tag).SetName($"{shape.name}_{(tag ? "TwoVsTwo" : "OneVsOne")}");
        }
    }
}
