using System.Collections.Generic;
using UnityEngine;

namespace DuelChaos.View
{
    // Where every zone and every hand of every seat lies on the board. Pure numbers: BoardView builds its zones from this and draws into them.
    // All positions are board pixels, y pointing down (like Ui.At): the top-left corner of a zone, the centre of a hand.
    //
    // The board (Jad, 2026-10-26, 2026-11-12, 2026-11-15, 2026-11-16 and 2026-11-17: ONE layout for every platform): every
    // player owns 5 columns, a Monster row and a Spell & Trap row, and ONE narrow pile column beside them with five slots, the Deck nearest its owner's hand: your own top to bottom
    // BN (Banished), GY (Graveyard), FZ (Field Zone: a card-shaped slot), EX (Extra Deck), DK (Deck); the opposing column is DK, EX, FZ, GY, BN. Every slot is as wide as the FZ slot.
    // The centre line between the teams stays empty, and the zones are as big as the screen allows.
    //
    //   Top bar:   DP SP M1 BP M2 EP   (the six phase buttons, centred, each with its full name in a small caption)
    //   1v1: your column on the left of your zones, the opponent's on the right of theirs (point symmetric); the zones of both stand in the same columns.
    //   2v2: each player's column on the OUTER side of their block, so the two teammates' zones stand close together. The opposing
    //        team's rows are the viewer's rows turned 180 degrees. The two players of a team show their team's one Field Spell in both FZ slots.
    //   The board lies right of the left column: HudView.LeftWidth.
    //   Hands: yours (big) under your block, every other hand small, peeking from the edge on its player's side.
    public class BoardLayout
    {
        public const int ColumnsPerBlock = 5;

        // One player's place on the board.
        public class Block
        {
            public int TeamSlot;       // 0 = the viewer's team (bottom half, cards upright), 1 = the other team (top half, turned 180 degrees)
            public int SeatIndex;      // top team: 0 = seat A, 1 = seat B. Bottom team: 0 = the viewer's own block (left), 1 = the teammate's (right)
            public readonly Vector2[] Monster = new Vector2[ColumnsPerBlock], SpellTrap = new Vector2[ColumnsPerBlock];
            public Vector2 Deck, Grave, Extra, Banished;   // the four chips of the pile column (top-left corners)
            public Vector2? Field;     // the FZ slot of the pile column (every block has one: a team's Field Zone is shown in each of its players' columns)
            public bool Bottom => TeamSlot == 0;
            public float CentreX;      // the middle of this player's zones, left to right: the player's hand lies under (bottom team) or over (top team) it

            // The rectangle that holds all of this player's zones and chips.
            public Rect Bounds(Vector2 zone, Vector2 chip)
            {
                float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
                void Take(Vector2 corner, Vector2 size)
                {
                    left = Mathf.Min(left, corner.x); top = Mathf.Min(top, corner.y);
                    right = Mathf.Max(right, corner.x + size.x); bottom = Mathf.Max(bottom, corner.y + size.y);
                }
                foreach (var corner in Monster) Take(corner, zone);
                foreach (var corner in SpellTrap) Take(corner, zone);
                Take(Deck, chip);
                Take(Grave, chip);
                Take(Extra, chip);
                Take(Banished, chip);
                return Rect.MinMaxRect(left, top, right, bottom);
            }
        }

        // One hand of cards: a fan around (CentreX, RestCentreY). The viewer's hand is face-up and big, a teammate's face-up and small, an
        // opponent's only backs. RestCentreY is where the middle card of an un-raised hand sits.
        public class HandPlan
        {
            public float CentreX, RestCentreY, CardWidth, CardHeight, Pitch, MaxWidth;
            public float FlyY;   // where an effect starts or ends a card that flies to or from this hand (a little off the fan, towards the edge)
            public float FanStep, FanMax;   // the angle between two neighbours, and the most an end card tilts (degrees)
        }

        public float Scale = 1;            // the size of a zone relative to the first design (BoardView.SlotW x SlotH)
        public float CentreY;              // the horizontal line between the two teams (the backdrop's light lies under it)
        public float Width, Height;        // the board area this layout was made for
        public int ChipColumns;            // pile columns reserved beside a block's zones: 2 (1v1: yours on the left, the opponent's on the right, the zones aligned) or 1 (2v2: one on the outer side)
        public float ColumnGap, BlockGap, RowGap, MinCentreGap, ChipGap, Margin;   // the gaps: tight, the zones get as big as possible (shrunk together when the zone would get too small)
        public Vector2 FieldSize;          // the FZ slot in the pile column: the shape of a card, as wide as the column when the column is tall enough
        public Vector2 ChipSize;           // a pile chip (Deck, Graveyard, Extra, Banished) as drawn: the width of the pile column, two short lines (label over count)
        // What a finger gets (touch only, invisible): a chip takes a tap this tall and a Field slot one this wide, the tuned minimum where the layout has the room.
        public float PileWidth, ChipTapWidth;   // the drawn width of every slot of the pile column (the FZ slot's), and the tap width of a chip
        public float MinTap, ChipTapHeight, FieldTapWidth, FieldTapHeight, ColumnSlotGap, ChipPairGap;   // the space beside the FZ slot of a pile column, and between two chips
        public float MinZoneWidth, MaxZoneWidth;     // the zone limits (LayoutTuning.board)
        public float FieldSlotGap, FieldClearance;   // the gap between the phase bar and the hands beside it; the free air under the phase bar
        public float CentreSpareShare, TopSpareShare;   // how the spare height is shared (see Rows)
        // Look numbers the board view reads when it draws (copied here so a layout is one self-contained set of numbers).
        public float CaptionSize, ActiveBorderPad, DefenceScale, GraveCardScale;
        // The hands (LayoutTuning.hand): sizes, how much shows, and the raise / fan / tilt a hand card does.
        public float ViewerCardW, ViewerCardH, ViewerPitch, ViewerMaxWidth, ViewerShown;
        public float OtherCardW, OtherCardH, OtherPitch, OtherMaxWidth, OtherShown;
        public int HandsAcross;
        public float FoeHandWidth, FoeHandMinX, FoeHandXShare;
        public float HandGap, HandClearance, GearClearance;
        public float RaisedScale, RaisedBottomGap, FanStep, FanMax, PointerTilt;
        public readonly List<Block> Blocks = new List<Block>();   // bottom row first, each row left to right
        public HandPlan ViewerHand;        // the seat the screen faces
        public HandPlan MateHand;          // its teammate (2v2 only, otherwise null)
        public readonly List<HandPlan> FoeHands = new List<HandPlan>();   // the opposing seats, in SeatIndex order
        public bool IsTag => Blocks.Count > 2;

        // The top of the highest zone or chip, and the widest span of all blocks: what the tilt scale fits to the screen (BoardTilt.FitScale).
        public float ContentTop { get { var all = AllBounds(); return all.yMin; } }
        public float ContentWidth { get { var all = AllBounds(); return all.width; } }
        // Where the content should start so it clears the top band: the phase buttons plus a little.
        public float FieldBottomClearance => TopBandHeight;

        private Rect AllBounds()
        {
            var all = Blocks[0].Bounds(ZoneSize, PileSlotSize);
            for (int i = 1; i < Blocks.Count; i++)
            {
                var one = Blocks[i].Bounds(ZoneSize, PileSlotSize);
                all = Rect.MinMaxRect(Mathf.Min(all.xMin, one.xMin), Mathf.Min(all.yMin, one.yMin), Mathf.Max(all.xMax, one.xMax), Mathf.Max(all.yMax, one.yMax));
            }
            return all;
        }

        public float ZoneWidth => BoardView.SlotW * Scale;
        public float ZoneHeight => BoardView.SlotH * Scale;
        public Vector2 ZoneSize => new Vector2(ZoneWidth, ZoneHeight);
        // A slot of the pile column as drawn (PileWidth wide, centred in the ChipSize.x column): what block bounds and hands measure against.
        public Vector2 PileSlotSize => new Vector2(PileWidth, ChipSize.y);

        // The phase buttons take the top band; the zones start under it. Under the bottom row: the part of your hand that shows.
        // (A chip holds two lines, the two letters over the count, at 18 units.)
        // The top band: the phase buttons with their distance from the top edge, and a little air under them.
        private float TopBandHeight => HudView.PhaseBarY + HudView.PhaseBarHeight + FieldClearance;
        private static float Ratio => BoardView.SlotH / BoardView.SlotW;

        // The biggest zone width that lets `columns` columns (in `blocks` blocks) fit across the board and four rows (plus the gaps) fit down it, with
        // every gap scaled by `gapFactor` (1 = the tuned gaps).
        private static float FitZoneWidth(BoardLayout l, int blocks, float topBar, float bottomRoom, float gapFactor)
        {
            int columns = blocks * ColumnsPerBlock;
            float columnGap = l.ColumnGap * gapFactor, blockGap = l.BlockGap * gapFactor;
            float sideColumns = l.ChipColumns * (l.ChipSize.x + l.ChipGap * gapFactor);
            float byWidth = (l.Width - 2 * l.Margin - (columns - 1) * columnGap - (blocks - 1) * (blockGap - columnGap) - blocks * sideColumns) / columns;
            float byHeight = (l.Height - topBar - bottomRoom - 2 * l.RowGap * gapFactor - l.MinCentreGap * gapFactor) / 4 / Ratio;
            return Mathf.Min(byWidth, byHeight);
        }

        // The zone width with the zone limits: never wider than the maximum (the room left over goes to the centre line, see Rows). Under the minimum the
        // five gaps shrink together, as little as it takes (bisection), until the minimum is reached; if even no gaps at all is not enough, the safe
        // area wins and the zones take that width. Never reads below the safe area, never allocates.
        private static float FitLimitedZoneWidth(BoardLayout l, int blocks, float topBar, float bottomRoom)
        {
            float width = FitZoneWidth(l, blocks, topBar, bottomRoom, 1);
            if (width < l.MinZoneWidth)
            {
                float lo = 0, hi = 1;   // lo reaches the minimum (or nothing does), hi does not
                if (FitZoneWidth(l, blocks, topBar, bottomRoom, 0) >= l.MinZoneWidth)
                    for (int i = 0; i < 12; i++)
                    {
                        float mid = (lo + hi) / 2;
                        if (FitZoneWidth(l, blocks, topBar, bottomRoom, mid) >= l.MinZoneWidth) lo = mid; else hi = mid;
                    }
                width = FitZoneWidth(l, blocks, topBar, bottomRoom, lo);
                l.ColumnGap *= lo; l.BlockGap *= lo; l.RowGap *= lo; l.MinCentreGap *= lo; l.ChipGap *= lo;
                LayoutTuning.Report("board.columnGap", l.ColumnGap);
                LayoutTuning.Report("board.blockGap", l.BlockGap);
                LayoutTuning.Report("board.rowGap", l.RowGap);
                LayoutTuning.Report("board.centreGap", l.MinCentreGap);
                LayoutTuning.Report("board.chipGap", l.ChipGap);
            }
            return Mathf.Min(width, l.MaxZoneWidth);
        }

        // The 1v1 board: the viewer's seat at the bottom, the opponent's at the top (width x height = the board area in pixels).
        public static BoardLayout OneVsOne(float width, float height)
        {
            var layout = NewLayout(width, height, chipColumns: 2);
            Dimensions(layout, 1, out float topBar, out float bottomRoom, out float pitch);
            float BlockX(int block) => (width - BlockSpan(layout, pitch, 1)) / 2;
            Rows(layout, layout.ZoneHeight, topBar, bottomRoom, out float topSpellY, out float topMonsterY, out float bottomMonsterY, out float bottomSpellY);

            var mine = MakeBlock(layout, 0, 0, BlockX(0), pitch, topMonsterY, topSpellY, bottomMonsterY, bottomSpellY, singleBlock: true);
            var foe = MakeBlock(layout, 1, 0, BlockX(0), pitch, topMonsterY, topSpellY, bottomMonsterY, bottomSpellY, singleBlock: true);
            layout.Blocks.Add(mine);
            layout.Blocks.Add(foe);
            foreach (var block in layout.Blocks) block.CentreX = block.Bounds(layout.ZoneSize, layout.PileSlotSize).center.x;

            // The fan is centred on your zones, which stand off the board's middle by the pile column: it never reaches past either edge.
            float viewerWidth = Mathf.Min(layout.ViewerMaxWidth, 2 * Mathf.Min(mine.CentreX - layout.Margin, width - layout.Margin - mine.CentreX));
            layout.ViewerHand = layout.ViewerHandPlan(mine.CentreX, viewerWidth);
            LayoutTuning.Report("hand.viewerMaxWidth", viewerWidth);
            // The opponent's hand hangs from the top edge on the left: the phase buttons stand in the middle of the top bar.
            float foeHandX = Mathf.Max(layout.FoeHandMinX, width * layout.FoeHandXShare);
            float foeHandWidth = layout.FoeHandWidth;
            foeHandWidth = Mathf.Min(foeHandWidth, 2 * (FieldSlotsLeft(layout) - layout.HandClearance));   // (a narrow phone board: the hand stays left of the phase bar)
            foeHandX = Mathf.Min(foeHandX, FieldSlotsLeft(layout) - layout.HandClearance - foeHandWidth / 2);   // never over the phase bar
            (foeHandX, foeHandWidth) = InsideBoard(layout, foeHandX, foeHandWidth);
            layout.FoeHands.Add(layout.OtherTopHandPlan(foeHandX, foeHandWidth));
            LayoutTuning.Report("hand.viewerPitch", layout.ViewerHand.Pitch);
            LayoutTuning.Report("hand.foeHandWidth", foeHandWidth);
            return layout;
        }

        // The 2v2 board: four blocks of 5 columns, the viewer's team at the bottom with the viewer's own block on the LEFT (Jad, 2026-10-26: my cards are
        // always on the left), the teammate's on the right; the opposing team's row is the viewer's row turned 180 degrees.
        public static BoardLayout TwoVsTwo(float width, float height)
        {
            var layout = NewLayout(width, height, chipColumns: 1);   // one chip column on the outer side of each block
            Dimensions(layout, 2, out float topBar, out float bottomRoom, out float pitch);
            float x0 = (width - BlockSpan(layout, pitch, 2)) / 2;
            float secondBlockX = x0 + BlockWidth(layout, pitch) + layout.BlockGap;
            Rows(layout, layout.ZoneHeight, topBar, bottomRoom, out float topSpellY, out float topMonsterY, out float bottomMonsterY, out float bottomSpellY);

            var viewerBlock = MakeBlock(layout, 0, 0, x0, pitch, topMonsterY, topSpellY, bottomMonsterY, bottomSpellY);
            var mateBlock = MakeBlock(layout, 0, 1, secondBlockX, pitch, topMonsterY, topSpellY, bottomMonsterY, bottomSpellY);
            var topA = MakeBlock(layout, 1, 0, x0, pitch, topMonsterY, topSpellY, bottomMonsterY, bottomSpellY);
            var topB = MakeBlock(layout, 1, 1, secondBlockX, pitch, topMonsterY, topSpellY, bottomMonsterY, bottomSpellY);
            layout.Blocks.Add(viewerBlock);
            layout.Blocks.Add(mateBlock);
            layout.Blocks.Add(topA);
            layout.Blocks.Add(topB);
            foreach (var block in layout.Blocks) block.CentreX = block.Bounds(layout.ZoneSize, layout.PileSlotSize).center.x;

            // Your hand under your own block, your teammate's under theirs, the opponents' over theirs.
            float blockWidth = viewerBlock.Bounds(layout.ZoneSize, layout.PileSlotSize).width;   // the drawn block: its zones and the slot column
            // Both big, each kept inside its block's width: your hand ends at the right edge of your Banished chip, your teammate's starts at the left
            // edge of his, so the two never meet in the middle however many cards they hold (Jad, 2026-10-26).
            // The two hands sit side by side under their blocks: the cards shrink so six fit across a block without covering each other's stats bar.
            float handScale = Mathf.Min(1, blockWidth / layout.HandsAcross / layout.ViewerPitch);
            layout.ViewerHand = layout.ViewerHandPlan(viewerBlock.CentreX, blockWidth, handScale);
            layout.MateHand = layout.ViewerHandPlan(mateBlock.CentreX, blockWidth, handScale);
            // Over their own blocks, but never over the phase bar: the left hand stops short of its left end, the right one of its right end.
            float leftWidth = Mathf.Min(layout.OtherMaxWidth, 2 * (FieldSlotsLeft(layout) - layout.HandClearance - layout.Margin));
            LayoutTuning.Report("hand.otherMaxWidth", leftWidth);
            float leftX = Mathf.Min(topA.CentreX, FieldSlotsLeft(layout) - layout.HandClearance - leftWidth / 2);
            (leftX, leftWidth) = InsideBoard(layout, leftX, leftWidth);
            layout.FoeHands.Add(layout.OtherTopHandPlan(leftX, leftWidth));
            float rightWidth = Mathf.Max(0, Mathf.Min(layout.OtherMaxWidth, width - FieldSlotsRight(layout) - layout.HandClearance - layout.Margin - layout.GearClearance));   // (a narrow board: the hand stays inside it, left of the gear button)
            float rightX = Mathf.Max(topB.CentreX, FieldSlotsRight(layout) + layout.HandClearance + rightWidth / 2);
            layout.FoeHands.Add(layout.OtherTopHandPlan(Mathf.Min(rightX, width - layout.Margin - layout.GearClearance - rightWidth / 2), rightWidth));
            LayoutTuning.Report("hand.viewerPitch", layout.ViewerHand.Pitch);
            return layout;
        }

        // The width of a block: its five columns and the chip columns beside them.
        private static float SideColumns(BoardLayout layout) => layout.ChipColumns * (layout.ChipSize.x + layout.ChipGap);
        private static float BlockWidth(BoardLayout layout, float pitch) => ColumnsPerBlock * pitch - layout.ColumnGap + SideColumns(layout);
        private static float BlockSpan(BoardLayout layout, float pitch, int blocks) => blocks * BlockWidth(layout, pitch) + (blocks - 1) * layout.BlockGap;

        // The zone size, the chip size and the room above and below the four rows of zones, for `blocks` blocks across.
        private static void Dimensions(BoardLayout layout, int blocks, out float topBar, out float bottomRoom, out float pitch)
        {
            topBar = layout.TopBandHeight;
            bottomRoom = layout.ViewerShown * layout.ViewerCardH + layout.HandGap;   // a free gap, then the part of your hand that shows
            // (the board lies between the left column and the screen's edge, so its width is already what is left)
            float w = FitLimitedZoneWidth(layout, blocks, topBar, bottomRoom);
            layout.Scale = w / BoardView.SlotW;
            pitch = w + layout.ColumnGap;
            SizeThePileColumn(layout);
        }

        // The pile column spans both rows of a block. Four chips (two lines each) and the card-shaped FZ slot share its height; the slots are spread evenly. A tuned
        // chip height never passes what fits (inert at the defaults), the FZ slot takes what the chips leave (at most a card the width of the column), and the tap
        // areas (touch) take the minimum out of the gaps.
        private static void SizeThePileColumn(BoardLayout layout)
        {
            const float minField = 40;
            float columnHeight = 2 * layout.ZoneHeight + layout.RowGap, width = layout.ChipSize.x, gap = layout.ChipGap;
            float chip = Mathf.Min(layout.ChipSize.y, (columnHeight - 4 * gap - minField) / 4);
            float field = Mathf.Clamp(columnHeight - 4 * chip - 4 * gap, minField, Mathf.Round(width * Ratio));
            layout.ChipSize = new Vector2(width, chip);
            layout.FieldSize = new Vector2(Mathf.Min(width, field / Ratio), field);
            layout.PileWidth = layout.FieldSize.x;   // every slot of the column is as wide as the FZ slot
            layout.ChipTapWidth = Mathf.Max(layout.PileWidth, layout.MinTap);   // a narrow column still gives a full tap: it reaches into the gaps beside it
            float even = Mathf.Max(0, (columnHeight - 4 * chip - field) / 4);
            // Two chips stand a full tap apart where the column allows: the FZ slot (it only shows a card) gives up its gaps for it.
            layout.ChipPairGap = Mathf.Clamp(layout.MinTap - chip, even, 2 * even);
            layout.ColumnSlotGap = 2 * even - layout.ChipPairGap;
            layout.ChipTapHeight = Mathf.Max(chip, Mathf.Min(chip + layout.ChipPairGap, layout.MinTap));
            layout.FieldTapHeight = Mathf.Max(field, Mathf.Min(field + layout.ColumnSlotGap, layout.MinTap));
            layout.FieldTapWidth = Mathf.Max(layout.FieldSize.x, layout.MinTap);
            LayoutTuning.Report("board.chipHeight", chip);
            LayoutTuning.Report("board.fieldHeight", field);
        }

        // One block: the 5 + 5 zones and the pile column beside them. The top team's zones are mirrored (zone i stands in column 4 - i).
        private static Block MakeBlock(BoardLayout layout, int teamSlot, int seatIndex, float blockX, float pitch,
                                       float topMonsterY, float topSpellY, float bottomMonsterY, float bottomSpellY, bool singleBlock = false)
        {
            bool top = teamSlot == 1;
            var block = new Block { TeamSlot = teamSlot, SeatIndex = seatIndex };
            bool rightBlock = singleBlock ? top : seatIndex == 1;
            // 1v1: your column on the left of the zones, the opponent's on the right (the zones of both stay in the same columns). 2v2: the column on the block's
            // outer side (the left block's left, the right block's right).
            bool columnLeft = singleBlock ? !top : !rightBlock;
            float zonesX = blockX + (layout.ChipColumns == 2 || columnLeft ? layout.ChipSize.x + layout.ChipGap : 0);
            for (int i = 0; i < ColumnsPerBlock; i++)
            {
                float x = zonesX + (top ? ColumnsPerBlock - 1 - i : i) * pitch;
                block.Monster[i] = new Vector2(x, top ? topMonsterY : bottomMonsterY);
                block.SpellTrap[i] = new Vector2(x, top ? topSpellY : bottomSpellY);
            }
            // The column is never rotated, only its order is: the Deck stands nearest its owner's hand. Yours top to bottom BN, GY, FZ, EX, DK; the opposing one DK, EX, FZ, GY, BN.
            // Every slot is as wide as the FZ slot, centred in the column.
            float columnX = (columnLeft ? blockX : zonesX + ColumnsPerBlock * pitch - layout.ColumnGap + layout.ChipGap) + (layout.ChipSize.x - layout.PileWidth) / 2;
            float rowsTop = top ? topSpellY : bottomMonsterY;
            float step = layout.ChipSize.y + layout.ChipPairGap;
            float first = rowsTop, second = first + step, fieldY = second + layout.ChipSize.y + layout.ColumnSlotGap, third = fieldY + layout.FieldSize.y + layout.ColumnSlotGap, fourth = third + step;
            block.Field = new Vector2(columnX, fieldY);
            block.Deck = new Vector2(columnX, top ? first : fourth);
            block.Extra = new Vector2(columnX, top ? second : third);
            block.Grave = new Vector2(columnX, top ? third : second);
            block.Banished = new Vector2(columnX, top ? fourth : first);
            return block;
        }

        private static BoardLayout NewLayout(float width, float height, int chipColumns)
        {
            var t = LayoutTuning.Current;   // read once per layout pass: the numbers below are copies
            var b = t.board;
            var h = t.hand;
            return new BoardLayout
            {
                Width = width, Height = height, ChipColumns = chipColumns,
                ColumnGap = b.columnGap, BlockGap = b.blockGap, RowGap = b.rowGap, MinCentreGap = b.centreGap, ChipGap = b.chipGap, Margin = b.margin,
                MinTap = t.touch.minTap,
                ChipSize = new Vector2(b.chipWidth, b.chipHeight),
                MinZoneWidth = b.minZoneWidth, MaxZoneWidth = b.maxZoneWidth,
                FieldSlotGap = b.fieldSlotGap, FieldClearance = b.fieldClearance,
                CentreSpareShare = b.centreSpareShare, TopSpareShare = b.topSpareShare,
                CaptionSize = b.captionSize, ActiveBorderPad = b.activeBorderPad, DefenceScale = b.defenceScale, GraveCardScale = b.graveCardScale,
                ViewerCardW = h.viewerCardWidth, ViewerCardH = h.viewerCardHeight, ViewerPitch = h.viewerPitch, ViewerMaxWidth = h.viewerMaxWidth, ViewerShown = h.viewerShown,
                OtherCardW = h.otherCardWidth, OtherCardH = h.otherCardHeight, OtherPitch = h.otherPitch, OtherMaxWidth = h.otherMaxWidth, OtherShown = h.otherShown,
                HandsAcross = h.handsAcross,
                FoeHandWidth = h.foeHandWidth, FoeHandMinX = h.foeHandMinX, FoeHandXShare = h.foeHandXShare,
                HandGap = h.handGap, HandClearance = h.handClearance,
                GearClearance = t.topBar.gearSize + t.topBar.gearMargin + 12,   // the gear's width, its distance from the edge and a gap
                RaisedScale = h.raisedScale, RaisedBottomGap = h.raisedBottomGap, FanStep = h.fanStep, FanMax = h.fanMax, PointerTilt = h.pointerTilt
            };
        }

        // The four rows. What is left over after the biggest zones went in goes mostly into the middle (the empty centre line), and the rest above
        // and below, so the board stays centred between the top bar and the hand.
        private static void Rows(BoardLayout layout, float h, float topBar, float bottomRoom, out float topSpellY, out float topMonsterY, out float bottomMonsterY, out float bottomSpellY)
        {
            float used = 4 * h + 2 * layout.RowGap + layout.MinCentreGap;
            float spare = Mathf.Max(0, layout.Height - topBar - bottomRoom - used);
            float centreGap = layout.MinCentreGap + spare * layout.CentreSpareShare;
            topSpellY = topBar + spare * layout.TopSpareShare;
            topMonsterY = topSpellY + h + layout.RowGap;
            bottomMonsterY = topMonsterY + h + centreGap;
            bottomSpellY = bottomMonsterY + h + layout.RowGap;
            layout.CentreY = (topMonsterY + h + bottomMonsterY) / 2;
        }

        // Hands (Jad, 2026-10-26): every hand peeks in from the screen edge on its own player's side: the bottom team's from the bottom edge, the other
        // team's from the top edge. Every hand shows half of its cards by default (Jad, 2026-10-26). The viewer's and the teammate's are big; the opponents'
        // are small, the same size for all of them (sizes: LayoutTuning.hand). RestCentreY is the middle card's centre: the edge cuts the card where the visible part ends.
        private HandPlan ViewerHandPlan(float centreX, float maxWidth, float scale = 1)
        {
            float w = ViewerCardW * scale, h = ViewerCardH * scale;
            return new HandPlan
            {
                CentreX = centreX, RestCentreY = Height - ViewerShown * h + h / 2, CardWidth = w, CardHeight = h,
                Pitch = ViewerPitch * scale, MaxWidth = maxWidth, FlyY = Height - ViewerShown * h / 2, FanStep = FanStep, FanMax = FanMax
            };
        }

        // The board starts right at the left column: the opponent's hand on the left stays on the board, between its edge margin and the phase bar.
        private static (float centreX, float width) InsideBoard(BoardLayout layout, float centreX, float width)
        {
            width = Mathf.Min(width, FieldSlotsLeft(layout) - layout.HandClearance - layout.Margin);
            return (Mathf.Clamp(centreX, layout.Margin + width / 2, FieldSlotsLeft(layout) - layout.HandClearance - width / 2), width);
        }

        private HandPlan OtherTopHandPlan(float centreX, float maxWidth) => new HandPlan
        {
            CentreX = centreX, RestCentreY = OtherShown * OtherCardH - OtherCardH / 2, CardWidth = OtherCardW, CardHeight = OtherCardH,
            Pitch = OtherPitch, MaxWidth = maxWidth, FlyY = OtherShown * OtherCardH / 2, FanStep = FanStep, FanMax = FanMax
        };

        // The top of the part of your hand that shows (the pile row must stay above it).
        public float ViewerHandTop => Height - ViewerShown * ViewerHand.CardHeight;

        // The phase buttons stand in the middle of the top band: the hands beside it keep clear of them.
        private static float CentreBand(BoardLayout layout) => HudView.PhaseBarWidth;
        private static float FieldSlotsLeft(BoardLayout layout) => layout.Width / 2 - CentreBand(layout) / 2 - layout.FieldSlotGap;
        private static float FieldSlotsRight(BoardLayout layout) => layout.Width / 2 + CentreBand(layout) / 2 + layout.FieldSlotGap;
    }
}
