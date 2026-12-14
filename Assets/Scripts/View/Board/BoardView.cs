using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The kinds of zone on the board (used to tell the card viewer which zone is hovered).
    public enum ZoneKind { Monster, SpellTrap, Field, Grave, Deck, Fusion, Banished }

    // The centre of the screen (Docs/mockups/board-1v1.png): the zones of every player and the hands. The backdrop behind them is BackdropView.
    // It draws whatever the engine state is right now; it never changes that state.
    //
    // WHERE the zones and hands lie is decided by a BoardLayout (the 1v1 board, or the 2v2 board with four blocks). The board makes one Block of
    // zones for every player of the layout and draws each seat into its block. Which seat sits in which block is only known at Refresh, because
    // hot-seat turns the table round: the viewer's team always takes the bottom blocks.
    // The layout (BoardLayout has the diagram): every player has 5 columns of a Monster and a Spell & Trap Zone, and four pile chips (DK, EX, GY, BN) beside
    // them (1v1: yours on the left, the opponent's on the right; 2v2: one column on each block's outer side). The Field Spell is the card-shaped FZ slot
    // in that column; the middle of the board stays empty. Zone size = the biggest that fits the board area.
    // Your hand is fanned along the bottom edge (half below the screen), the opponent's backs along the top edge.
    public partial class BoardView
    {
        // The design size of a zone (128 x 186, times Zoom): the layout scales it to what the board allows (BoardLayout.Scale). The tuned numbers (gaps, chips,
        // hands, the defence scale) are in LayoutTuning and reach the board through the BoardLayout.
        public const float Zoom = 1.12f;
        public const float SlotW = 128 * Zoom, SlotH = 186 * Zoom;
        private const float CardHalfWidth = 150, CardHalfHeight = 218;   // half the size of a card picture in its own units (it is 300 x 436)
        private const float UprightScale = SlotW / 300f;         // a 300 x 436 card -> 128 x 186

        // Callbacks set by DuelController. Hover also fires for cards the viewer may not see;
        // the controller decides what the card viewer shows.
        public Action<Card, RectTransform> CardClicked;    // the RectTransform is the clicked card view (to place the menu)
        public Action<Card> CardHovered;                    // hand cards (yours and your teammate's); field cards are covered by their zone
        public Action<ZoneKind, Seat, int> ZoneHovered;     // any zone: kind, the seat it belongs to, zone number (0-4 for monster and spell/trap zones)
        public Action ZoneUnhovered;                        // the pointer left a zone
        public Action<ZoneKind, Seat, int> ZoneClicked;     // the same, for a click on the zone (the graveyard opens the pile browser)
        public Action<Seat, int> FoeHandHovered;            // an opponent's hand: whose it is, and how many cards
        public Func<Card, string> TargetTag;                // while an attacker chooses: the short battle result over a target ("WIN · 700"), else null

        private readonly RectTransform root;
        private readonly CardView cardPrefab;
        private readonly float boardWidth;                  // in pixels: the layouts are made for it
        private BoardLayout layout;                         // where every zone and hand lies (the 1v1 board until SetLayout says otherwise)
        private readonly List<Block> blocks = new List<Block>();   // the zones of every player, in the order of layout.Blocks
        public bool ShowAllHands;                           // a replay: every hand is drawn face-up (the duel is over and nobody plays)
        private HandFan viewerFan, mateFan;                 // mateFan: only a layout with a teammate (2v2) has one
        private readonly List<HandFan> foeFans = new List<HandFan>();   // one per opposing seat, in seat order
        private readonly BackdropView backdrop;              // behind the board (null in the tests that build a board alone)
        private readonly List<Slot> allSlots = new List<Slot>();
        private ZoneKind? legalZones;                         // the viewer's empty zones of this kind glow (a hand card is selected)

        // Who sits at the screen, as of the last Refresh (null before the first one). The board is drawn for one viewer at a time (hot-seat turns it round),
        // so the controller asks the board (IsBottom, AngleOf...) instead of working out for itself which side a seat is on.
        private Seat viewerSeat;

        // What is drawn on the board, by place ("Slot_MyMonster0", "hand3"...). A redraw keeps a drawing whose signature (card, face,
        // position, highlight, stats) did not change, so a click does not rebuild every card (and does not restart the idle effects of the backs).
        private class Drawn
        {
            public string Signature;
            public readonly List<GameObject> Objects = new List<GameObject>();               // everything to remove when it changes
            public readonly List<(CardView view, Card card)> Views = new List<(CardView, Card)>();
        }
        private readonly Dictionary<string, Drawn> drawn = new Dictionary<string, Drawn>();
        private readonly HashSet<string> stillUsed = new HashSet<string>();
        private Drawn current;                                // the drawing being built right now (MakeCard adds its card to it)
        private readonly Dictionary<Card, int> cardIds = new Dictionary<Card, int>();

        private UiTheme Theme => Ui.Theme;

        // One zone on the board: its tile and, for deck and graveyard, a card count on a dark badge.
        private class Slot
        {
            public RectTransform Rect;
            public TextMeshProUGUI Count;
            public ZoneKind Kind;
            public Block Block;        // whose zone it is; the block knows its CURRENT seat (see SeatOfZone)
            public bool Occupied;
            public Image Glow;                  // soft glow over a zone where the selected hand card could go
            public float Width;                 // the zone's width on this layout (smaller on the 2v2 board): the tags over a card centre on it
            public TextMeshProUGUI Caption;     // the word of an empty pile / Field Zone (hidden while a card lies there)
            public Image Frame;                 // the zone's outline (see MakeSlot)
            public Image Fill;                  // the faint fill (also the raycast target: hover and clicks work on every zone)
            public bool DarkFill;               // a Spell & Trap zone: a darker fill than the monster row
            public float Height;
            public float CardScale;             // the scale of a card drawn in this zone (a Field slot in the top bar is small)
            public Image Dot;                   // a Banished counter: the dot in the colour of its player
            public bool Hover;
            public int Index;                   // the place in its row (0-4)
            public TextMeshProUGUI Mark;        // "BLOCKED" (Gilded Golem), made when first needed
            public float Phase;                 // so the zones do not pulse in step
        }

        // One player's place on the board: the zones the layout gives it. The seat that sits here changes when the table is turned round.
        private class Block
        {
            public BoardLayout.Block Plan;
            public Seat Seat;          // set by Refresh
            public readonly Slot[] Monster = new Slot[5], SpellTrap = new Slot[5];
            public Slot Deck, Extra, Grave, Banished;   // the four counter chips of the pile column (no cards are drawn in them); Extra: the Extra (Fusion) Deck
            public Slot Field;         // the FZ slot of the pile column: a card-shaped slot that shows the team's Field Spell (null when the plan has none)
            public Image Border;       // the glowing border round all of this player's zones: only the player on turn has it (fades in and out)
            public float Active;       // 0..1: how much of that border shows
        }

        public BoardView(RectTransform parent, CardView cardPrefab, float left, float width, float height, BackdropView backdrop = null, RectTransform flatParent = null)
        {
            this.cardPrefab = cardPrefab;
            this.backdrop = backdrop;
            boardWidth = width;
            boardHeight = height;
            layout = BoardLayout.OneVsOne(width, height);

            root = Ui.Rect(parent, "Board").At(left, 0, width, height);
            // The opposing hands stay flat at the top of the screen (not tilted back with the board), beside the phase buttons.
            flat = Ui.Rect(flatParent != null ? flatParent : parent, "BoardFlat").At(left, 0, width, height);
            BuildBoard();
        }

        private readonly RectTransform flat;   // same place as root, but not tilted
        private readonly float boardHeight;

        // The size of the board area (what the layouts are made for).
        public float Width => boardWidth;
        public float Height => boardHeight;
        public BoardLayout Layout => layout;

        // Rebuilds the zones and hands for another layout (the 2v2 board). Call it before the first Refresh: everything drawn so far is thrown away.
        public void SetLayout(BoardLayout layout)
        {
            Ui.Clear(flat);
            Ui.Clear(root);   // the old zones and hands with the cards drawn in them; they are detached at once, so Find() no longer sees them
            allSlots.Clear();
            blocks.Clear();
            viewerFan = mateFan = null;
            foeFans.Clear();
            drawn.Clear();
            stillUsed.Clear();
            current = null;

            this.layout = layout;
            BuildBoard();
        }

        // ---------------- Building the board from the layout ----------------

        // The zones of every player, then the hands.
        private void BuildBoard()
        {
            // The piles first, then the rows column by column across the blocks (a Monster Zone before the Spell & Trap Zone beside it). The board has
            // always been made in this order, and it decides which zone is drawn over a tag that sticks out of its neighbour (a battle tag over a
            // foe's monster reaches into the Spell & Trap Zone above it).
            foreach (var plan in layout.Blocks)
                blocks.Add(MakePiles(plan));
            for (int i = 0; i < 5; i++)
                foreach (var block in blocks)
                {
                    block.Monster[i] = MakeSlot(block, ZoneKind.Monster, i, block.Plan.Monster[i]);
                    block.SpellTrap[i] = MakeSlot(block, ZoneKind.SpellTrap, i, block.Plan.SpellTrap[i]);
                }

            // Hands last, so they are drawn over the field (a raised hand card covers part of the bottom row). The viewer's hand is the very last:
            // it lies over the teammate's.
            for (int k = 0; k < layout.FoeHands.Count; k++)
                foeFans.Add(MakeFan(layout.FoeHands[k], k == 0 ? "FoeHand" : "FoeHand" + (k + 1), FoeKeyPrefix(k), false, flat));
            if (layout.MateHand != null)
                mateFan = MakeFan(layout.MateHand, "MateHand", "mate", true);
            viewerFan = MakeFan(layout.ViewerHand, "Hand", "hand", true);
        }

        // The pile column of one player: Deck, Extra Deck, Graveyard and Banished chips and the FZ slot.
        private Block MakePiles(BoardLayout.Block plan)
        {
            var block = new Block { Plan = plan };
            block.Deck = MakeSlot(block, ZoneKind.Deck, 0, plan.Deck);
            block.Extra = MakeSlot(block, ZoneKind.Fusion, 0, plan.Extra);   // the Extra Deck (Fusion): a counter chip; a click opens the pile browser on its Fusion tab (your own only)
            block.Grave = MakeSlot(block, ZoneKind.Grave, 0, plan.Grave);       // the Graveyard: a counter chip, the pile browser shows the cards
            block.Banished = MakeSlot(block, ZoneKind.Banished, 0, plan.Banished);   // cards removed from play: a counter chip, no cards
            if (plan.Field.HasValue) block.Field = MakeSlot(block, ZoneKind.Field, 0, plan.Field.Value);

            // The glowing border: the card-highlight frame (a line and a soft glow outwards), 9-sliced round everything this player owns.
            const float lineScale = 1.3f;   // texture pixels per canvas unit: a line about 3 units thick
            var bounds = plan.Bounds(layout.ZoneSize, layout.PileSlotSize);
            float reach = 18 / lineScale;   // the frame sprite's own edge sits 18 px in from the sprite's border
            float pad = layout.ActiveBorderPad;
            block.Border = Ui.Image(root, "BlockBorder", Color.clear, FxSprites.Frame);
            block.Border.type = Image.Type.Sliced;
            block.Border.pixelsPerUnitMultiplier = lineScale;
            block.Border.raycastTarget = false;
            block.Border.rectTransform.At(bounds.xMin - reach - pad, bounds.yMin - reach - pad, bounds.width + 2 * (reach + pad), bounds.height + 2 * (reach + pad));
            block.Border.transform.SetAsFirstSibling();   // behind every zone and hand
            block.Border.gameObject.SetActive(false);
            return block;
        }

        // An empty holder for the cards of one hand (a full-board rectangle: the cards place themselves inside it).
        private HandFan MakeFan(BoardLayout.HandPlan plan, string containerName, string keyPrefix, bool onViewerSide, RectTransform parent = null) => new HandFan
        {
            Plan = plan, Container = Ui.Rect(parent != null ? parent : root, containerName).At(0, 0, boardWidth, boardHeight), KeyPrefix = keyPrefix, OnViewerSide = onViewerSide
        };

        // The names of an opponent's hand cards in `drawn`. The 1v1 board keeps "foehand<i>"; the 2v2 board has two opponents, so the hand's number comes
        // first ("foehand1_<i>") and the keys of one hand never start like the keys of the other.
        private string FoeKeyPrefix(int handIndex) => layout.IsTag ? $"foehand{handIndex}_" : "foehand";

        // A face-up Field Spell washes the backdrop in the theme's accent colour.
        private static Color FieldColour(Card fieldSpell) => Ui.Theme.critical;

        // Empty zones of this kind on your side glow softly (null = none): where the selected hand card could go.
        public void SetLegalZones(ZoneKind? kind) => legalZones = kind;

        // The middle of the board, where a chain's cards gather.
        public float CentreY => layout.CentreY;   // the line between the two teams, from the top of the board
        public Vector3 BoardCentre() => root.TransformPoint(new Vector3(root.rect.width / 2, -layout.CentreY, 0));

        // Every frame: the zones' look (the tuner changes it live), the glowing legal zones and the border of the player on turn.
        // moving = false freezes the motion (reduced motion: the "Instant" speed).
        public void Tick(float dt, bool moving)
        {
            float pulse = moving ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 0.9f) : 0;
            ApplyStyle(moving, pulse);
            ApplyActiveBorders(dt, moving, pulse);
        }

        // The zones in the Two Worlds style: a glass fill and a thin edge in the team's colour (you-colour: your team, foe-colour: the
        // foe), faint at rest; the edge lights up under the pointer, while the zone holds a card, and pulses where the selected card could go.
        private float appliedOutlineWidth = -1;

        public static Color ActiveBorderColour(bool yours) => yours ? Ui.Theme.you : Ui.Theme.foe;   // never rift light: rift light is the critical moment

        public static Color ZoneEdgeColour(bool yours, bool hover, bool legal, bool holding, float pulse)
        {
            var c = yours ? Ui.Theme.you : Ui.Theme.foe;
            float alpha = hover ? 0.95f : legal ? 0.55f + 0.35f * pulse : holding ? 0.6f : Ui.Theme.board.edgeAlpha;
            return new Color(c.r, c.g, c.b, alpha);
        }

        public static Color ZoneFillColour(ZoneKind kind)
        {
            var glass = Ui.Theme.panel;
            return new Color(glass.r, glass.g, glass.b, kind == ZoneKind.SpellTrap ? Ui.Theme.board.glassFillDark : Ui.Theme.board.glassFill);
        }

        private void ApplyStyle(bool moving, float pulse)
        {
            var style = Theme.board;
            bool widthChanged = !Mathf.Approximately(appliedOutlineWidth, style.outlineWidth);
            appliedOutlineWidth = style.outlineWidth;
            float legalPulse = moving ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.5f) : 1;
            foreach (var slot in allSlots)
            {
                bool yours = slot.Block.Plan.Bottom;
                bool legal = IsLegalZone(slot) || ZonePickState(slot) != 0;   // + the zones of an open zone question
                bool field = slot.Kind == ZoneKind.Field;
                bool holdsCard = !IsChip(slot.Kind) && slot.Occupied;
                slot.Frame.color = ZoneEdgeColour(yours, slot.Hover, legal, holdsCard || field, pulse);   // a Field slot always shows its team's outline: it is a card slot, not a button
                if (slot.Fill != null) slot.Fill.color = ZoneFillColour(slot.Kind);
                if (slot.Dot != null) slot.Dot.color = yours ? Theme.you : Theme.foe;
                if (slot.Caption != null)
                {
                    slot.Caption.gameObject.SetActive(!slot.Occupied);
                    slot.Caption.color = field ? (yours ? Theme.you : Theme.foe) : new Color(Theme.muted.r, Theme.muted.g, Theme.muted.b, style.labelAlpha);
                }
                if (widthChanged)
                {
                    float pad = FxSprites.ZoneInset / (2f / Mathf.Max(0.5f, style.outlineWidth));
                    slot.Frame.pixelsPerUnitMultiplier = 2f / Mathf.Max(0.5f, style.outlineWidth);
                    slot.Frame.rectTransform.At(-pad, -pad, slot.Width + 2 * pad, slot.Height + 2 * pad);
                }
                slot.Glow.gameObject.SetActive(legal);
                if (legal) slot.Glow.color = new Color(1, 1, 1, 0.45f + 0.35f * legalPulse);
                ApplyZoneMarks(slot);   // a chosen zone, a blocked zone
            }
        }

        // Does this zone glow now? Only the viewer's OWN empty zones of the selected kind do (not the teammate's, not the opponents'). A team has one
        // Field Zone tile, so for it the viewer's team is enough.
        // The seat on turn: its zones glow (Jad, 2026-10-19: show whose turn it is on the board).
        private Seat activeSeat;
        private readonly Dictionary<Card, (string zone, int attack, int defense)> lastStats = new Dictionary<Card, (string, int, int)>();   // what each monster showed the last time it was drawn

        // The effect that rolled a monster's numbers (one StatsChangedMessage) tells the board what the card shows now, so the redraw at the end of the
        // effects does not roll them a second time.
        public void NoteShownStats(Card card, int attack, int defense)
        {
            if (lastStats.TryGetValue(card, out var known)) lastStats[card] = (known.zone, attack, defense);
        }

        // The player on turn has a glowing border round all of their zones (Jad, 2026-10-26: the zones themselves stay almost clear).
        private void ApplyActiveBorders(float dt, bool moving, float pulse)
        {
            var style = Theme.board;
            foreach (var block in blocks)
            {
                if (block.Border == null) continue;
                float target = activeSeat != null && block.Seat == activeSeat ? 1 : 0;
                block.Active = moving ? Mathf.MoveTowards(block.Active, target, dt / Mathf.Max(0.01f, style.activeFade)) : target;
                var colour = ActiveBorderColour(block.Plan.Bottom);
                block.Border.color = new Color(colour.r, colour.g, colour.b, style.activeAlpha * block.Active * (0.8f + 0.2f * pulse));
                block.Border.gameObject.SetActive(block.Active > 0.001f);
            }
        }

        private bool IsLegalZone(Slot slot)
        {
            if (!legalZones.HasValue || slot.Kind != legalZones.Value || slot.Occupied || viewerSeat == null) return false;
            return slot.Kind == ZoneKind.Field ? slot.Block.Plan.Bottom : slot.Block.Seat == viewerSeat;
        }

        // ---- Who sits where, and how big their cards are (the controller asks the board; it does not work this out from the viewer) ----

        // True when the seat is drawn on the bottom half of the board: the viewer, or a seat of its team (a team shares one side).
        // Before the first Refresh nobody is placed yet, so every seat counts as bottom.
        public bool IsBottom(Seat seat) => viewerSeat == null || seat.Team == viewerSeat.Team;

        // Every card is drawn upright, the opponents' too: each player sees the table from their own side (Jad, 2026-10-26: all cards readable).
        // (Every caller asks per seat, so a layout that turns a side round again only has to change this.)
        public float AngleOf(Seat seat) => 0;

        // The scale of a card in a seat's zones (standing, or lying on its side in defense) and in its hand.
        // Every seat of a layout has the same zone size (the 2v2 board draws them all at 70%), but the callers already ask per seat.
        public float ZoneCardScale(Seat seat) => UprightScale * layout.Scale;
        public float DefenseCardScale(Seat seat) => layout.DefenceScale * layout.Scale;
        // A card on the FZ slot of the pile column (small) and a card flying into a Banished counter (tiny).
        public float FieldCardScale(Seat seat) => layout.FieldSize.x / 300f;
        public float BanishedCardScale(Seat seat) => layout.PileWidth / 436f;   // (about a ninth of a card: it shrinks into the chip)
        // A card that flies into or out of a Graveyard counter: small, but big enough to be seen.
        public float GraveCardScale(Seat seat) => layout.GraveCardScale;
        public float HandCardScale(Seat seat) => HandFanOf(seat).Plan.CardWidth / 300f;

        // ---- Where things are, for the effects (world positions: the effects layer converts them) ----

        public Vector3 ZoneCentre(Seat seat, ZoneKind kind, int index)
        {
            var rect = ZoneRect(seat, kind, index);
            return rect.TransformPoint(rect.rect.center);
        }

        // The rectangle of a zone or a pile chip (the effects pulse the chip that takes a card).
        public RectTransform ZoneRect(Seat seat, ZoneKind kind, int index)
        {
            var block = BlockOf(seat);
            Slot slot;
            switch (kind)
            {
                case ZoneKind.Monster: slot = block.Monster[index]; break;
                case ZoneKind.SpellTrap: slot = block.SpellTrap[index]; break;
                case ZoneKind.Field: slot = FieldSlotOf(seat); break;
                case ZoneKind.Grave: slot = block.Grave; break;
                case ZoneKind.Fusion: slot = block.Extra; break;
                case ZoneKind.Deck: slot = block.Deck; break;
                case ZoneKind.Banished: slot = block.Banished; break;
                default: slot = block.Deck; break;
            }
            return slot.Rect;
        }

        // The block a seat is drawn in. Before the first Refresh no block has a seat yet: the first one (the viewer's) stands in.
        private Block BlockOf(Seat seat)
        {
            foreach (var block in blocks)
                if (block.Seat == seat) return block;
            return blocks[0];
        }

        // The Field Zone tile of a seat's team: in 2v2 the two players share one tile, and only one of the two blocks has it.
        private Slot FieldSlotOf(Seat seat)
        {
            Slot first = null;
            foreach (var block in blocks)
            {
                if (block.Field == null) continue;
                if (block.Seat != null && block.Seat.Team == seat.Team) return block.Field;
                if (first == null) first = block.Field;
            }
            return first;   // before the first Refresh no block has a seat yet
        }

        // The picture of a card as last drawn (null if it is not on the board, e.g. it is about to be summoned).
        // Only the field and piles: a card that is still in a hand on screen (the board is drawn late) is not "on the field" yet.
        public CardView ViewOf(Card card) => ViewIn(card, key => !IsHandKey(key));

        private static bool IsHandKey(string key) => key.StartsWith("hand") || key.StartsWith("mate") || key.StartsWith("foehand");

        private CardView ViewIn(Card card, Func<string, bool> placeKey) =>
            drawn.Where(entry => placeKey(entry.Key)).SelectMany(entry => entry.Value.Views)
                .Where(entry => entry.view != null && entry.card == card).Select(entry => entry.view).FirstOrDefault();

        // The picture of a card in a hand, as drawn now (an effect starts from where the card really is). The viewer's and the teammate's hands show
        // their cards, so they are known by card; an opponent's hand shows only backs (none is "the" card), so the middle one of that hand stands in.
        public CardView HandViewOf(Card card, Seat handOwner)
        {
            var fan = HandFanOf(handOwner);
            if (fan.OnViewerSide) return ViewIn(card, key => key.StartsWith(fan.KeyPrefix));
            var backs = drawn.Where(entry => entry.Key.StartsWith(fan.KeyPrefix)).SelectMany(entry => entry.Value.Views)
                .Select(entry => entry.view).Where(view => view != null).ToList();
            return backs.Count == 0 ? null : backs[backs.Count / 2];
        }

        public Vector3 CentreOf(RectTransform rect) => rect.TransformPoint(rect.rect.center);

        // The seat a zone reports to the callbacks. Asked when the pointer acts, not when the zone is made, because a redraw can put another seat in the
        // block (null before the first Refresh: a zone belongs to nobody yet). A team's Field Zone is one tile: it reports the seat whose Field Zone
        // really holds the Field Spell, which is the seat the card viewer looks it up on.
        private static Seat SeatOfZone(Block block, ZoneKind kind)
        {
            var seat = block.Seat;
            if (seat == null || kind != ZoneKind.Field) return seat;
            foreach (var teamSeat in seat.Team.Seats)
                if (teamSeat.FieldSpell != null) return teamSeat;
            return seat;
        }

        // The name of a zone, which is also the key of its drawing. The 1v1 board keeps "Slot_My<Kind><i>" / "Slot_Foe<Kind><i>"; on the 2v2 board
        // the seat's number (0 = A, 1 = B) goes in as well ("Slot_My1Monster0"), because two blocks stand on each side and the names must differ.
        private string SlotName(Block block, ZoneKind kind, int index)
        {
            string side = block.Plan.Bottom ? "My" : "Foe";
            string seat = layout.IsTag ? block.Plan.SeatIndex.ToString() : "";
            return "Slot_" + side + seat + kind + index;
        }

        // How big a zone is: the normal zones follow the layout's Scale; the Field slot in the top bar and the Banished counter have sizes of their own.
        private static bool IsChip(ZoneKind kind) => kind != ZoneKind.Monster && kind != ZoneKind.SpellTrap && kind != ZoneKind.Field;   // the pile row: Deck, Graveyard, Extra, Banished are counter chips, not tiles

        private Vector2 SizeOf(ZoneKind kind)
        {
            if (kind == ZoneKind.Field) return layout.FieldSize;
            if (IsChip(kind)) return new Vector2(layout.PileWidth, layout.ChipSize.y);
            return new Vector2(SlotW * layout.Scale, SlotH * layout.Scale);
        }

        // One zone of a block at the given top-left corner of the board. Only an outline and a glass fill (the backdrop shows through); the colours come
        // from the theme's board style every frame (ApplyStyle).
        private Slot MakeSlot(Block block, ZoneKind kind, int index, Vector2 position)
        {
            var size = SizeOf(kind);
            float w = size.x, h = size.y;
            float scale = w / SlotW;   // the badge and the caption follow the zone's size
            Slot slot = null;   // made at the end; the hover callbacks below need it
            var rect = Ui.Rect(root, SlotName(block, kind, index)).At(position.x, position.y, w, h);
            var fill = rect.gameObject.AddComponent<Image>();   // the glass fill, and the raycast target: hover and the viewer work on every zone
            fill.sprite = UiSprites.Solid(UiTheme.RadiusPanel);
            fill.type = Image.Type.Sliced;
            fill.color = Color.clear;
            var clicker = rect.gameObject.AddComponent<Clickable>();
            clicker.Inspect = true;
            // The card of a pile (the top card of a Graveyard, a Deck) lifts under the pointer like any other card.
            bool pile = kind == ZoneKind.Deck;
            clicker.HoverStart = () =>
            {
                var seat = SeatOfZone(block, kind);
                if (seat != null) ZoneHovered?.Invoke(kind, seat, index);
                if (slot != null) slot.Hover = true;
                if (pile) rect.GetComponentInChildren<CardView>()?.Feel.SetLift(true);
            };
            clicker.HoverEnd = () =>
            {
                ZoneUnhovered?.Invoke();
                if (slot != null) slot.Hover = false;
                if (pile) rect.GetComponentInChildren<CardView>()?.Feel.SetLift(false);
            };
            if (pile)
            {
                clicker.PointerMoved = point => rect.GetComponentInChildren<CardView>()?.Feel.Tilt(point);
            }
            clicker.Clicked = () =>
            {
                var seat = SeatOfZone(block, kind);
                if (seat != null) ZoneClicked?.Invoke(kind, seat, index);
            };

            if (IsChip(kind))
            {
                // A counter chip: a narrow box with two short lines (the label over the count). No cards are drawn here. On touch it takes a tap in a taller, invisible area.
                if (HudView.Compact)
                {
                    float padX = -(layout.ChipTapWidth - w) / 2, padY = -(layout.ChipTapHeight - h) / 2;
                    fill.raycastPadding = new Vector4(padX, padY, padX, padY);
                }
                var chipBox = Ui.Image(rect, "Tile", Color.white, FxSprites.ZoneFrame);   // an outline like the zones' (ApplyStyle colours and sizes it)
                chipBox.type = Image.Type.Sliced;
                chipBox.raycastTarget = false;
                var dot = Ui.Image(rect, "Dot", Theme.muted, FxSprites.Glow);
                dot.raycastTarget = false;
                dot.rectTransform.At(8, (h - 14) / 2, 14, 14);
                dot.gameObject.SetActive(false);   // a chip is too narrow for it: the text takes the whole width
                var number = Ui.Text(rect, "Count", "", ChipFontSize, Theme.text, Theme.bodyBold, TextAlignmentOptions.Center);
                number.rectTransform.At(ChipPadding / 2, 0, w - ChipPadding, h);
                number.textWrappingMode = TextWrappingModes.NoWrap;
                number.lineSpacing = ChipLineSpacing;
                number.raycastTarget = false;
                slot = new Slot
                {
                    Rect = rect, Count = number, Kind = kind, Block = block, Width = w, Height = h, Frame = chipBox, Fill = fill, Dot = dot, CardScale = BanishedCardScale(null),
                    Glow = Ui.Image(rect, "Glow", Color.clear), Phase = allSlots.Count * 0.7f
                };
                slot.Glow.raycastTarget = false;
                slot.Glow.gameObject.SetActive(false);
                allSlots.Add(slot);
                return slot;
            }

            // The outline: a thin rounded line, drawn a little bigger than the zone.
            var frameImage = Ui.Image(rect, "Tile", Color.white, FxSprites.ZoneFrame);
            frameImage.type = Image.Type.Sliced;
            frameImage.raycastTarget = false;
            string caption = CaptionFor(kind);
            TextMeshProUGUI captionText = null;
            bool fieldSlot = kind == ZoneKind.Field;
            // The FZ slot is small: touch takes a tap in a bigger, invisible area (it stays inside the pile column's gaps).
            if (fieldSlot && HudView.Compact)
            {
                float padX = -(layout.FieldTapWidth - w) / 2, padY = -(layout.FieldTapHeight - h) / 2;
                fill.raycastPadding = new Vector4(padX, padY, padX, padY);
            }
            if (caption != null && (scale >= 0.4f || fieldSlot))
            {
                var text = captionText = Ui.Text(rect, "Caption", caption, fieldSlot ? ChipFontSize : layout.CaptionSize * Mathf.Max(scale, 0.7f), Theme.muted, Theme.bodyBold, TextAlignmentOptions.Center);
                text.rectTransform.Fill();
                text.characterSpacing = fieldSlot ? 0 : 4;
                text.raycastTarget = false;
                text.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // A soft glow for "you could put the selected card here" (the selectable-slot picture, sized to the zone).
            float glowScale = w / 84f;
            var glow = Ui.Image(rect, "Glow", Color.clear, Theme.slotSelectable);
            glow.raycastTarget = false;
            glow.rectTransform.At((w - 116 * glowScale) / 2, (h - 148 * glowScale) / 2, 116 * glowScale, 148 * glowScale);
            glow.gameObject.SetActive(false);

            slot = new Slot
            {
                Rect = rect, Kind = kind, Block = block, Glow = glow, Width = w, Height = h, Frame = frameImage, Fill = fill,
                Caption = captionText, DarkFill = kind == ZoneKind.SpellTrap, Index = index,
                CardScale = kind == ZoneKind.Field ? FieldCardScale(null) : UprightScale * layout.Scale,
                Phase = allSlots.Count * 0.7f
            };
            appliedOutlineWidth = -1;   // the next frame sizes the outline for the style's width
            allSlots.Add(slot);
            return slot;
        }

        // The word shown in an empty pile or Field slot (null = none: Monster and Spell & Trap zones are told apart by their row).
        // A pile chip's text: the two letters (DK, EX, GY, BN) over the number, two short lines (18 units, the smallest text), centred, with ChipPadding to spare
        // at the sides. (A full word does not fit the narrow column at 18 units.)
        public const float ChipPadding = 4;
        public const float ChipFontSize = 18;
        private const float ChipLineSpacing = -10;   // percent of the line height: two lines of 18 units fit the chip
        public static string ChipText(string letters, int count) => $"{letters}\n{count}";

        private static string CaptionFor(ZoneKind kind)
        {
            switch (kind)
            {
                case ZoneKind.Deck: return "DECK";
                case ZoneKind.Field: return "FZ";   // Field Zone: the column is too narrow for the word
                case ZoneKind.Fusion: return "EXTRA";
                default: return null;
            }
        }
    }
}
