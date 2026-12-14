using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Nothing lies over anything else (Jad, 2026-10-26): no piece of the HUD (LP chips, turn banner, gear button, phase buttons) may cover a zone, a
    // pile chip, a Field slot or a hand of the board. The HUD is built for real (as in HudLayoutFitTests) and its rects are moved into the board's
    // coordinates (origin top-left of the board area, y down) to meet the rects of BoardLayout.
    public class HudBoardOverlapTests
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

        // A notch on the left and right, a home bar at the bottom, in screen pixels (y from the bottom).
        private static Rect NotchOf(int w, int h) => Rect.MinMaxRect(60, 40, w - 60, h - 20);

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool notch in new[] { false, true })
                    foreach (bool tag in new[] { false, true })
                        foreach (bool compact in new[] { false, true })
                            yield return new TestCaseData(shape.w, shape.h, notch, tag, compact)
                                .SetName($"{shape.name}_{(notch ? "Notch" : "NoNotch")}_{(tag ? "TwoVsTwo" : "OneVsOne")}_{(compact ? "Compact" : "Desktop")}");
        }

        private RectTransform BuildHud(ScreenMetrics metrics, bool compact, bool tag)
        {
            HudView.Compact = compact;
            HudView.CanvasWidth = metrics.SafeWidth;
            rootObject = new GameObject("HudTestRoot", typeof(RectTransform));
            var root = (RectTransform)rootObject.transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(metrics.SafeWidth, metrics.SafeHeight);
            new HudView(root).PlacePhaseBar(HudView.BoardWidthFor(metrics.SafeWidth));
            return root;
        }

        // The shown pieces of the HUD in board coordinates. The side panel of the desktop layout lies left of the board, so it can never meet a board rect.
        internal static List<(string label, Rect rect)> HudRects(RectTransform root)
        {
            var result = new List<(string, Rect)>();
            var corners = new Vector3[4];
            foreach (RectTransform child in root)
            {
                if (child.anchorMin != child.anchorMax || !child.gameObject.activeSelf) continue;
                child.GetWorldCorners(corners);
                var low = root.InverseTransformPoint(corners[0]);
                var high = root.InverseTransformPoint(corners[2]);
                result.Add((child.name, Rect.MinMaxRect(low.x - root.rect.xMin - HudView.LeftWidth, root.rect.yMax - high.y,
                                                        high.x - root.rect.xMin - HudView.LeftWidth, root.rect.yMax - low.y)));
            }
            return result;
        }

        internal static List<(string label, Rect rect)> BoardRects(BoardLayout layout)
        {
            var rects = new List<(string, Rect)>();
            for (int b = 0; b < layout.Blocks.Count; b++)
            {
                var block = layout.Blocks[b];
                for (int i = 0; i < 5; i++)
                {
                    rects.Add(($"block{b}.Monster{i}", new Rect(block.Monster[i], layout.ZoneSize)));
                    rects.Add(($"block{b}.SpellTrap{i}", new Rect(block.SpellTrap[i], layout.ZoneSize)));
                }
                rects.Add(($"block{b}.Deck", new Rect(block.Deck, layout.PileSlotSize)));
                rects.Add(($"block{b}.Extra", new Rect(block.Extra, layout.PileSlotSize)));
                rects.Add(($"block{b}.Grave", new Rect(block.Grave, layout.PileSlotSize)));
                rects.Add(($"block{b}.Banished", new Rect(block.Banished, layout.PileSlotSize)));
                if (block.Field.HasValue) rects.Add(($"block{b}.Field", new Rect(block.Field.Value, layout.FieldSize)));
            }
            void Hand(string name, BoardLayout.HandPlan hand)
            {
                if (hand == null) return;
                bool top = hand.RestCentreY < layout.Height / 2;
                float y0 = top ? 0 : hand.RestCentreY - hand.CardHeight / 2, y1 = top ? hand.RestCentreY + hand.CardHeight / 2 : layout.Height;
                rects.Add((name, Rect.MinMaxRect(hand.CentreX - hand.MaxWidth / 2, y0, hand.CentreX + hand.MaxWidth / 2, y1)));
            }
            Hand("ViewerHand", layout.ViewerHand);
            Hand("MateHand", layout.MateHand);
            for (int i = 0; i < layout.FoeHands.Count; i++) Hand($"FoeHand{i}", layout.FoeHands[i]);
            return rects;
        }

        [TestCaseSource(nameof(Cases))]
        public void NoHudPieceCoversAZoneAChipAFieldSlotOrAHand(int w, int h, bool notch, bool tag, bool compact)
        {
            var metrics = ScreenMetrics.Of(w, h, notch ? NotchOf(w, h) : new Rect(0, 0, w, h), compact);
            var root = BuildHud(metrics, compact, tag);
            float boardWidth = HudView.BoardWidthFor(metrics.SafeWidth);
            var layout = tag ? BoardLayout.TwoVsTwo(boardWidth, metrics.SafeHeight) : BoardLayout.OneVsOne(boardWidth, metrics.SafeHeight);

            var hud = HudRects(root);
            Assert.GreaterOrEqual(hud.Count, 8, "the test must see the phase buttons, the gear button and the LP chips");
            var problems = new List<string>();
            foreach (var (hudLabel, hudRect) in hud)
                foreach (var (boardLabel, boardRect) in BoardRects(layout))
                {
                    float across = Mathf.Min(hudRect.xMax, boardRect.xMax) - Mathf.Max(hudRect.xMin, boardRect.xMin);
                    float down = Mathf.Min(hudRect.yMax, boardRect.yMax) - Mathf.Max(hudRect.yMin, boardRect.yMin);
                    if (across > 0.5f && down > 0.5f) problems.Add($"{hudLabel} {hudRect} covers {boardLabel} {boardRect} by {across:0} x {down:0}");
                }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
