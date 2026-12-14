using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Every zone, counter, Field slot, hand and the phase bar of BoardLayout must lie inside the safe area, on every screen shape of CLAUDE.md
    // ("UI and resolution"). The layout is a pure function of the board area, so no scene is needed.
    public class BoardLayoutFitTests
    {
        public static readonly (string name, int w, int h)[] Shapes =
        {
            ("1920x1080", 1920, 1080), ("2400x1080", 2400, 1080), ("1920x1200", 1920, 1200), ("1024x768", 1024, 768), ("1280x720", 1280, 720)
        };

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var shape in Shapes)
                foreach (bool tag in new[] { false, true })
                    foreach (bool compact in new[] { false, true })
                        yield return new TestCaseData(shape.w, shape.h, tag, compact).SetName($"{shape.name}_{(tag ? "TwoVsTwo" : "OneVsOne")}_{(compact ? "Compact" : "Desktop")}");
        }

        // The board area as DuelController gives it to the layout: right of the side panel (a phone has none), full canvas height.
        private static BoardLayout Make(int screenW, int screenH, bool tag, bool compact, out Rect safe)
        {
            var metrics = ScreenMetrics.Of(screenW, screenH, new Rect(0, 0, screenW, screenH), compact);   // no notch in the matrix
            float width = metrics.FullWidth - HudView.LeftWidthFor(compact);   // the board lies right of the left column
            safe = new Rect(0, 0, width, metrics.Height);   // the safe area is the whole board area
            return tag ? BoardLayout.TwoVsTwo(width, metrics.Height) : BoardLayout.OneVsOne(width, metrics.Height);
        }

        private static void Add(List<(string, Rect)> rects, string label, Vector2 corner, Vector2 size) => rects.Add((label, new Rect(corner, size)));

        private static List<(string label, Rect rect)> Rects(BoardLayout layout)
        {
            var rects = new List<(string, Rect)>();
            var zone = layout.ZoneSize;
            for (int b = 0; b < layout.Blocks.Count; b++)
            {
                var block = layout.Blocks[b];
                string who = $"block{b}";
                for (int i = 0; i < 5; i++)
                {
                    Add(rects, $"{who}.Monster{i}", block.Monster[i], zone);
                    Add(rects, $"{who}.SpellTrap{i}", block.SpellTrap[i], zone);
                }
                Add(rects, $"{who}.Deck", block.Deck, layout.PileSlotSize);
                Add(rects, $"{who}.Extra", block.Extra, layout.PileSlotSize);
                Add(rects, $"{who}.Grave", block.Grave, layout.PileSlotSize);
                Add(rects, $"{who}.Banished", block.Banished, layout.PileSlotSize);
                if (block.Field.HasValue) Add(rects, $"{who}.Field", block.Field.Value, layout.FieldSize);
            }
            // The phase bar is centred on the board area (HudView.PlacePhaseBar).
            var bar = HudView.PhaseBarRect(layout.Width);
            Add(rects, "PhaseBar", bar.position, bar.size);
            return rects;
        }

        // A hand rests partly beyond its edge on purpose (held cards), so only the sideways extent of the fan is checked.
        private static List<(string label, Rect rect)> Hands(BoardLayout layout)
        {
            var hands = new List<(string, BoardLayout.HandPlan)>();
            if (layout.ViewerHand != null) hands.Add(("ViewerHand", layout.ViewerHand));
            if (layout.MateHand != null) hands.Add(("MateHand", layout.MateHand));
            for (int i = 0; i < layout.FoeHands.Count; i++) hands.Add(($"FoeHand{i}", layout.FoeHands[i]));
            var result = new List<(string, Rect)>();
            foreach (var (label, hand) in hands)
            {
                // MaxWidth is the whole fan, card width included (BoardView.FanSpacing). A zero-height rect at the resting centre line: the cards hang past the edge by design.
                result.Add((label, new Rect(hand.CentreX - hand.MaxWidth / 2, hand.RestCentreY, hand.MaxWidth, 0)));
            }
            return result;
        }

        [TestCaseSource(nameof(Cases))]
        public void ZonesCountersFieldsAndPhaseBarLieInsideTheSafeArea(int w, int h, bool tag, bool compact)
        {
            var layout = Make(w, h, tag, compact, out var safe);
            var outside = new List<string>();
            foreach (var (label, rect) in Rects(layout))
                if (rect.xMin < safe.xMin - 0.5f || rect.yMin < safe.yMin - 0.5f || rect.xMax > safe.xMax + 0.5f || rect.yMax > safe.yMax + 0.5f)
                    outside.Add($"{label} {rect} outside {safe}");
            Assert.IsEmpty(outside, string.Join("\n", outside));
        }

        [TestCaseSource(nameof(Cases))]
        public void HandsLieInsideTheSafeAreaSideways(int w, int h, bool tag, bool compact)
        {
            var layout = Make(w, h, tag, compact, out var safe);
            var outside = new List<string>();
            foreach (var (label, rect) in Hands(layout))
                if (rect.xMin < safe.xMin - 0.5f || rect.xMax > safe.xMax + 0.5f)
                    outside.Add($"{label} fan {rect} outside {safe}");
            Assert.IsEmpty(outside, string.Join("\n", outside));
        }

        [TestCaseSource(nameof(Cases))]
        public void ZoneStaysBigEnoughToTap(int w, int h, bool tag, bool compact)
        {
            var layout = Make(w, h, tag, compact, out _);
            Assert.GreaterOrEqual(layout.ZoneWidth, 40, "zone width in canvas units");
            Assert.GreaterOrEqual(layout.ZoneHeight, 40, "zone height in canvas units");
        }

        // An iPhone 13 Pro in landscape: 2532 x 1170, the notch takes 141 px on the left, the home bar 63 px at the bottom.
        public static readonly Rect NotchedPhoneSafeArea = Rect.MinMaxRect(141, 63, 2391, 1170);

        [TestCase(false)]
        [TestCase(true)]
        public void NotchedPhoneLayoutFitsTheSafeArea(bool tag)
        {
            var metrics = ScreenMetrics.Of(2532, 1170, NotchedPhoneSafeArea, true);
            float width = metrics.SafeWidth - HudView.LeftWidthFor(true);
            var layout = tag ? BoardLayout.TwoVsTwo(width, metrics.SafeHeight) : BoardLayout.OneVsOne(width, metrics.SafeHeight);
            var area = new Rect(0, 0, width, metrics.SafeHeight);
            var outside = new List<string>();
            foreach (var (label, rect) in Rects(layout))
                if (rect.xMin < -0.5f || rect.yMin < -0.5f || rect.xMax > area.xMax + 0.5f || rect.yMax > area.yMax + 0.5f)
                    outside.Add($"{label} {rect} outside {area}");
            Assert.IsEmpty(outside, string.Join("\n", outside));
        }

        // The pile row of your blocks must not lie under your hand, or the hand would cover the chips.
        [TestCaseSource(nameof(Cases))]
        public void PileRowStaysAboveYourHand(int w, int h, bool tag, bool compact)
        {
            var layout = Make(w, h, tag, compact, out _);
            foreach (var block in layout.Blocks)
                if (block.Bottom)
                    Assert.LessOrEqual(block.Deck.y + layout.ChipSize.y, layout.ViewerHandTop + 0.5f, "the pile row lies above the part of your hand that shows");
        }

        // Nothing lies over anything else (Jad, 2026-10-26): no two hands overlap, and no hand covers a Field slot or a pile chip.
        [TestCaseSource(nameof(Cases))]
        public void HandsCoverNeitherEachOtherNorFieldSlotsNorChips(int w, int h, bool tag, bool compact)
        {
            var layout = Make(w, h, tag, compact, out _);
            var hands = new List<(string, Rect)>();
            void Add(string name, BoardLayout.HandPlan hand)
            {
                if (hand == null) return;
                float top = hand.RestCentreY < layout.Height / 2 ? 0 : hand.RestCentreY - hand.CardHeight / 2;
                float bottom = hand.RestCentreY < layout.Height / 2 ? hand.RestCentreY + hand.CardHeight / 2 : layout.Height;
                hands.Add((name, Rect.MinMaxRect(hand.CentreX - hand.MaxWidth / 2, top, hand.CentreX + hand.MaxWidth / 2, bottom)));
            }
            Add("viewer", layout.ViewerHand);
            Add("mate", layout.MateHand);
            for (int i = 0; i < layout.FoeHands.Count; i++) Add("foe" + i, layout.FoeHands[i]);

            var others = new List<(string, Rect)>();
            foreach (var block in layout.Blocks)
            {
                if (block.Field.HasValue) others.Add(("Field", new Rect(block.Field.Value, layout.FieldSize)));
                foreach (var chip in new[] { block.Deck, block.Grave, block.Extra, block.Banished }) others.Add(("chip", new Rect(chip, layout.PileSlotSize)));
            }
            var problems = new List<string>();
            for (int i = 0; i < hands.Count; i++)
            {
                for (int j = i + 1; j < hands.Count; j++)
                    if (hands[i].Item2.Overlaps(hands[j].Item2)) problems.Add($"{hands[i].Item1} hand {hands[i].Item2} overlaps {hands[j].Item1} hand {hands[j].Item2}");
                foreach (var (name, rect) in others)
                    if (hands[i].Item2.Overlaps(rect)) problems.Add($"{hands[i].Item1} hand {hands[i].Item2} overlaps {name} {rect}");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // The zones of the two blocks of a team are in two groups; the viewer's own block is the left one.
        [Test]
        public void YourOwnBlockIsTheLeftOne()
        {
            var layout = Make(1920, 1080, true, false, out _);
            var mine = layout.Blocks.Find(b => b.Bottom && b.SeatIndex == 0);
            var mate = layout.Blocks.Find(b => b.Bottom && b.SeatIndex == 1);
            Assert.Less(mine.CentreX, mate.CentreX);
            Assert.AreEqual(mine.CentreX, layout.ViewerHand.CentreX, 0.01f, "your big hand lies under your own block");
            Assert.AreEqual(mate.CentreX, layout.MateHand.CentreX, 0.01f);
        }

        // Jad, 2026-10-26: however many cards the two players hold, their hands never meet in the middle: yours ends at the right edge of your
        // Banished chip, your teammate's starts at the left edge of his.
        [TestCaseSource(nameof(Cases))]
        public void TeamHandsStayInsideTheirOwnBlocks(int w, int h, bool tag, bool compact)
        {
            if (!tag) return;
            var layout = Make(w, h, true, compact, out _);
            var mine = layout.Blocks.Find(b => b.Bottom && b.SeatIndex == 0).Bounds(layout.ZoneSize, layout.PileSlotSize);
            var mate = layout.Blocks.Find(b => b.Bottom && b.SeatIndex == 1).Bounds(layout.ZoneSize, layout.PileSlotSize);
            Assert.LessOrEqual(layout.ViewerHand.CentreX + layout.ViewerHand.MaxWidth / 2, mine.xMax + 0.5f, "your hand ends at the right edge of your block");
            Assert.GreaterOrEqual(layout.MateHand.CentreX - layout.MateHand.MaxWidth / 2, mate.xMin - 0.5f, "your teammate's hand starts at the left edge of his block");
            Assert.AreEqual(layout.ViewerHand.CardWidth, layout.MateHand.CardWidth, "the teammate's cards are as big as yours");
        }

        // One pile column per player (Jad, 2026-11-17): 1v1 yours on the left of your zones, the opponent's on the right of theirs; the Deck nearest its owner's hand.
        [Test]
        [Category("PhoneBoard")]
        public void APhoneOneVsOneBoardStandsOnePileColumnBesideEachPlayersZones()
        {
            var layout = Make(2400, 1080, false, true, out _);
            var mine = layout.Blocks.Find(b => b.Bottom);
            var foe = layout.Blocks.Find(b => !b.Bottom);
            float zone = layout.ZoneWidth;
            Assert.AreEqual(2, layout.ChipColumns);
            foreach (var chip in new[] { mine.Deck, mine.Extra, mine.Grave, mine.Banished, mine.Field.Value })
                Assert.LessOrEqual(chip.x + layout.PileWidth, mine.Monster[0].x + 0.01f, "your pile column lies left of your zones");
            foreach (var chip in new[] { foe.Deck, foe.Extra, foe.Grave, foe.Banished, foe.Field.Value })
                Assert.GreaterOrEqual(chip.x, foe.Monster[0].x + zone - 0.01f, "the opponent's pile column lies right of their zones");
            Assert.Less(mine.Banished.y, mine.Grave.y, "yours top to bottom: BN, GY, FZ, EX, DK");
            Assert.Less(mine.Grave.y, mine.Field.Value.y);
            Assert.Less(mine.Field.Value.y, mine.Extra.y);
            Assert.Less(mine.Extra.y, mine.Deck.y);
            Assert.Less(foe.Deck.y, foe.Extra.y, "the opponent's: DK, EX, FZ, GY, BN");
            Assert.Less(foe.Extra.y, foe.Field.Value.y);
            Assert.Less(foe.Field.Value.y, foe.Grave.y);
            Assert.Less(foe.Grave.y, foe.Banished.y);
            Assert.GreaterOrEqual(layout.ZoneHeight, 115f);
            Assert.GreaterOrEqual(layout.ZoneWidth, 80f);
            Assert.GreaterOrEqual(layout.ChipTapHeight, 48f, "a chip is a tap target (drawn shorter, its hit area padded)");
        }

        // A 2v2 board (Jad, 2026-11-17): one pile column per player on the OUTER side of the block, so the two teammates stand close together.
        [TestCaseSource(nameof(Cases))]
        public void ATwoVsTwoPhoneBoardStandsEachBlocksPileColumnOnItsOuterSide(int w, int h, bool tag, bool compact)
        {
            if (!tag || !compact) Assert.Pass();
            var layout = Make(w, h, true, true, out _);
            Assert.AreEqual(1, layout.ChipColumns);
            Assert.GreaterOrEqual(layout.ChipTapHeight, 48f, "a tap target (drawn shorter, its hit area padded)");
            Assert.GreaterOrEqual(layout.ChipTapWidth, 48f, "a tap target (the chip is drawn narrow, Jad 2026-11-22; its hit area is padded)");
            foreach (var block in layout.Blocks)
            {
                bool leftBlock = block.SeatIndex == 0;
                float zonesLeft = Mathf.Min(block.Monster[0].x, block.Monster[4].x);   // (the top team's zones are mirrored)
                float zonesRight = Mathf.Max(block.Monster[0].x, block.Monster[4].x) + layout.ZoneWidth;
                foreach (var chip in new[] { block.Deck, block.Extra, block.Grave, block.Banished, block.Field.Value })
                    Assert.AreEqual(block.Deck.x, chip.x, 0.01f, "one column");
                if (leftBlock) Assert.LessOrEqual(block.Deck.x + layout.PileWidth, zonesLeft + 0.01f, "the left block's pile column lies on its left");
                else Assert.GreaterOrEqual(block.Deck.x, zonesRight - 0.01f, "the right block's pile column lies on its right");
                bool top = !block.Bottom;   // yours BN, GY, FZ, EX, DK from the top; the opposing column DK, EX, FZ, GY, BN
                var order = top ? new[] { block.Deck, block.Extra, block.Field.Value, block.Grave, block.Banished } : new[] { block.Banished, block.Grave, block.Field.Value, block.Extra, block.Deck };
                for (int i = 1; i < order.Length; i++) Assert.Less(order[i - 1].y, order[i].y, "the column's order");
            }
            var mine = layout.Blocks[0];
            var mate = layout.Blocks[1];
            float gap = mate.Monster[0].x - (mine.Monster[4].x + layout.ZoneWidth);
            Assert.LessOrEqual(gap, 16.01f, "the teammates' zones are close together: no chips between them");
        }

        // Jad, 2026-11-16: the phone's left column is the desktop's (300 wide) and the board gets all the rest: no docked viewer takes width any more. The
        // zones are never under 75 units wide on a 2v2 board (they were 62 on a 16:9 phone with the viewer) and 85 on a 1v1 board.
        [TestCaseSource(nameof(Cases))]
        public void APhoneBoardGetsAllTheWidthRightOfTheColumnAndTheZonesAreBigEnough(int w, int h, bool tag, bool compact)
        {
            if (!compact) Assert.Pass();
            var metrics = ScreenMetrics.Of(w, h, new Rect(0, 0, w, h), true);
            var layout = Make(w, h, tag, true, out _);
            Assert.AreEqual(metrics.FullWidth - HudView.LeftWidthFor(true), layout.Width, 0.01f, "the board is everything right of the column");
            Assert.GreaterOrEqual(layout.ZoneWidth, tag ? 75f : 85f, "zone width");
            Assert.GreaterOrEqual(layout.Width, HudView.PhaseBarWidth + 2 * (88 / (BoardView.SlotH / BoardView.SlotW) + 8) + 16, "the board holds the top band");
        }

        // Prints the phone zone sizes in canvas units and in millimetres on a 6.5-inch 20:9 phone (2400 x 1080 px: 1.5 px per unit, 15.94 px per mm). Explicit:
        // run by hand, read the console.
        private static readonly string NL = System.Environment.NewLine;

        [Test, Explicit("prints the phone zone sizes")]
        public void PrintThePhoneZoneSizes()
        {
            var lines = new List<string>();
            foreach (var shape in Shapes)
                foreach (bool tag in new[] { false, true })
                    foreach (bool compact in new[] { false, true })
                    {
                        var metrics = ScreenMetrics.Of(shape.w, shape.h, new Rect(0, 0, shape.w, shape.h), compact);
                        var layout = Make(shape.w, shape.h, tag, compact, out _);
                        float unitMm = 1.5f / 15.94f;   // a unit is 1.5 px on the 2400 x 1080 phone (canvas 1600 x 720)
                        float s = metrics.Scale;
                        var hand = layout.ViewerHand;
                        lines.Add($"{shape.name} {(tag ? "2v2" : "1v1")} {(compact ? "Compact" : "Desktop")}: scale {s:0.###} px/unit, board {layout.Width:0} x {layout.Height:0} units; " +
                                  $"zone {layout.ZoneWidth:0.0} x {layout.ZoneHeight:0.0} units = {layout.ZoneWidth * s:0} x {layout.ZoneHeight * s:0} px; " +
                                  $"chip {layout.ChipSize.x:0} x {layout.ChipSize.y:0} units; field {layout.FieldSize.x:0} x {layout.FieldSize.y:0} units; " +
                                  $"hand {hand.CardWidth:0} x {hand.CardHeight:0} units = {hand.CardWidth * s:0} x {hand.CardHeight * s:0} px");
                    }
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/zone-sizes.txt"));
            System.IO.File.WriteAllText(path, string.Join(NL, lines));
            Debug.Log("ZONE SIZES -> " + path + NL + string.Join(NL, lines));
        }

        [TestCaseSource(nameof(Cases))]
        public void FieldSlotsDoNotCoverThePhaseBar(int w, int h, bool tag, bool compact)
        {
            var layout = Make(w, h, tag, compact, out _);
            var bar = HudView.PhaseBarRect(layout.Width);
            foreach (var block in layout.Blocks)
                if (block.Field.HasValue)
                    Assert.IsFalse(new Rect(block.Field.Value, layout.FieldSize).Overlaps(bar), $"Field slot {block.Field.Value} covers the phase bar");
        }
    }
}
