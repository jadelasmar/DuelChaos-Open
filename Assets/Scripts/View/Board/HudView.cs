using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // What the card viewer shows (Docs/mockups/hover-viewer.png). The controller fills one in; the viewer only draws it.
    public class ViewerInfo
    {
        public string Chip;             // "YOUR MONSTER ZONE", "OPPONENT · ZONE 3", ...
        public Color ChipColour;        // the zone group colour
        public string Name;
        public string TypeText;         // "Monster / Normal" or "Deck"
        public Card Card;               // a card face: gives the frame colours, level diamonds, subtype icon, ATK / DEF
        public bool Back;               // a card back in the art box (deck, opponent hand)
        public Sprite Tile;             // the tile of an empty zone, in the art box
        public Sprite Art;              // the picture of a real card (the whole card, or its sharp art alone), in the art box
        public bool ArtOnly;            // Art is the sharp art alone (square, no frame or text): the box is square
        public Color Accent;            // for things that are not a card: type line and border colour
        public Sprite BackSprite;       // which card back to show when Back is true (null = the default)
        public string Description;
    }

    // Everything around the board (Docs/mockups/board-1v1.png): the left panel (LP, turn banner, card viewer, log),
    // the phase column, the gear menu, the "why not" toast and the surrender confirmation.
    public partial class HudView
    {
        // The left column, ONE layout for every platform (Jad, 2026-11-16): the opponent's life points on top, the turn box (with the LOG button), the card viewer
        // (it takes what is left) and your life points at the bottom. The log opens over the board.
        // A desktop's column is its own, wider one (LayoutTuning.desktop): its canvas is 1600 units wide, and the wide card viewer needs the room.
        public static float LeftWidth => LeftWidthFor(Compact);   // where the board starts
        public static float LeftWidthFor(bool compact) => compact ? LayoutTuning.Current.leftColumn.width : LayoutTuning.Current.desktop.leftColumnWidth;
        // Set BEFORE the screen is built (DuelController does). Touch: bigger hit areas, no hover, the keyboard bar; the effects budget. It changes no rect you can see.
        public static bool Compact;
        public static float CanvasWidth = ScreenMetrics.ReferenceWidth;   // the width of the screen in canvas units (a 20:9 screen is wider than 1280)
        public static float BoardWidthFor(float safeWidth) => safeWidth - LeftWidth;   // the board lies right of the left column
        public const float DevStripHeight = 22, DevStripWidth = 56;
        private const float SurrenderMargin = 50, SurrenderGap = 20, SurrenderBottom = 34, SurrenderLift = 10;   // the surrender dialog's inner spacing; its size is LayoutTuning.prompts
        public RectTransform DevStrip;   // the place of the one DEV / LAB button in the left column (empty when neither is shown)
        private const float ToastSeconds = 2.5f, ToastFadeIn = 0.15f, ToastFadeOut = 0.2f;
        private const int LogLines = 600;   // the whole of a long duel (the strip shows the last 2, the expanded log scrolls through all of them)

        // The phase buttons: one row of six across the top of the board. A button shows its abbreviation at 22 units and the full phase name in a small caption
        // under it (the one text under 18 units: topBar.captionSize, 14 to 18).
        // (the default 88 x 56 holds the 18-unit STANDBY caption and is above the 48 tap minimum)
        private static float ButtonW => LayoutTuning.Current.topBar.phaseButtonWidth;
        private static float ButtonH => LayoutTuning.Current.topBar.phaseButtonHeight;
        private static float ButtonGap => LayoutTuning.Current.topBar.phaseGap;
        public static float PhaseBarY => LayoutTuning.Current.topBar.phaseBarY;
        public static float PhaseBarWidth => 6 * ButtonW + 5 * ButtonGap;
        public static float PhaseBarHeight => ButtonH;

        // The whole phase bar in board coordinates (x from the board's left edge, y down): centred in the top band.
        public static Rect PhaseBarRect(float boardWidth) => new Rect((boardWidth - PhaseBarWidth) / 2, PhaseBarY, PhaseBarWidth, PhaseBarHeight);

        // How one phase button looks. The current phase is a filled block (with a glow), a phase you may go to is
        // outlined, one ahead of us that is not allowed is dashed, the rest is dim.
        public struct PhaseLookInfo { public Color Fill, Edge, Label; public float Glow; public bool Dashed; }

        public static PhaseLookInfo PhaseLook(bool current, bool legal, bool past, bool automatic, bool yourTurn, UiTheme theme, Color accent)
        {
            if (current) return new PhaseLookInfo { Fill = accent, Edge = accent, Label = theme.bg, Glow = 0.5f };
            if (legal) return new PhaseLookInfo { Fill = theme.panel, Edge = accent, Label = accent };
            if (!past && !automatic && yourTurn) return new PhaseLookInfo { Fill = theme.bg, Edge = Color.clear, Label = theme.muted, Dashed = true };
            return new PhaseLookInfo { Fill = theme.raised, Edge = theme.raised, Label = theme.muted };
        }

        private static readonly string[] PhaseAbbr = { "DP", "SP", "M1", "BP", "M2", "EP" };
        private static readonly string[] PhaseCaption = { "DRAW", "STANDBY", "MAIN 1", "BATTLE", "MAIN 2", "END" };   // under the abbreviation, at LayoutTuning topBar.captionSize

        // Buttons the controller listens to.
        public Button[] PhaseButtons = new Button[6];   // index = (int)Phase
        public SettingsPanel Settings { get; private set; }   // the gear menu: the same panel as the start screen's, in the duel context
        public Button GearButton, SurrenderYes, SurrenderCancel, ExpandLogButton;   // ExpandLogButton: LOG in the turn box

        // How fast the LP numbers roll (1 = normal, bigger = faster; the "Animation speed" setting changes it).
        public static float LifeRollSpeed = 1;
        public Clickable FoeLifePanel;   // clicked as a target for direct attacks

        // How the turn box names whose turn it is: the player's name, else the deck's, else "Player n" (DuelController sets it; without it the seat label).
        public Func<Seat, string> TurnName = seat => seat.Label;

        private readonly LifePanel foe, you;
        private readonly RectTransform left;
        private readonly Image turnBannerBorder;
        private readonly TextMeshProUGUI turnLabel, toastText, logFull, logButtonLabel;
        private readonly Image toast;
        private readonly RectTransform logOverlay, menu, confirm;
        private ScrollRect logScroll;
        private readonly PhaseStyle[] phaseStyles = new PhaseStyle[6];
        private readonly bool[] phaseClickable = new bool[6];   // legal to go to now: only a click on these plays the confirm sound
        private readonly List<(LogLine line, Team about, Color colour)> log = new List<(LogLine, Team, Color)>();
        private Team viewerTeam;
        private CanvasGroup toastGroup;
        private Sequence toastSequence;   // fade in, hold for ToastSeconds, fade out, hide
        private bool logVisible = true, logExpanded;

        private CardViewerPanel cardViewer;   // the card viewer: in the left column, between the turn box and your life points

        private UiTheme Theme => Ui.Theme;

        private class LifePanel
        {
            public TextMeshProUGUI Label, Number;
            public Image Bar, Trail;   // Trail: a paler bar behind that drains slowly after a loss
            public Team Team;          // whose points this panel shows right now (the board flips in hot-seat)
            public SplitFlapNumber Flaps;   // the split-flap digits (the TMP "Number" stays as a hidden text)
            public Team FlapTeam;           // whose number the flaps show, and which value they were told: a change of either is a flip (a change of team just snaps)
            public int FlapValue = -1;
            public int NumberLp = int.MinValue;   // the number the hidden Number text shows (its string is made again only when this changes)
        }

        // A rebuilt screen keeps the log of the one it replaces.
        public void CopyLogFrom(HudView old)
        {
            log.AddRange(old.log);
            DrawLog();
        }

        // The numbers behind one team's LP display. Target = what the engine says; Shown rolls towards it; Trail follows later.
        private class LifeAnim
        {
            public float Shown, Target, Trail, Hold;
        }

        private readonly Dictionary<Team, LifeAnim> lives = new Dictionary<Team, LifeAnim>();
        private int startLife = 8000;

        // The parts of one phase button that change with its state.
        private class PhaseStyle
        {
            public Image Border, Fill, Glow;
            public TextMeshProUGUI Abbr, Caption;
            public GameObject Dashes;
        }

        // A taller screen gives the extra height to the card viewer: the pieces at the bottom (your life points, the toast) move down with the bottom edge.
        private float screenHeight;
        private const float TurnMaxSize = 22;
        private float turnTextWidth;
        private const float TightPlate = 70;   // below these heights the turn box and a life plate use their tight rows
        private readonly float columnMargin, columnInner, plateHeight, lpDigitSize;   // copied from LayoutTuning when the column is built

        public HudView(RectTransform parent)
        {
            var t = LayoutTuning.Current;
            var col = t.leftColumn;
            screenHeight = parent.rect.height;
            // ----- Left column -----
            float columnWidth = LeftWidthFor(Compact);
            columnMargin = col.margin;
            columnInner = columnWidth - 2 * col.margin;   // the width of a life plate, the turn box and the viewer
            // A phone has its own, tighter numbers (Touch group): its 720 units must hold the wide card viewer too.
            var tc = t.touch;
            plateHeight = Compact ? tc.plateHeight : t.desktop.plateHeight;
            lpDigitSize = Compact ? tc.lpDigitSize : col.lpDigitSize;
            float plateTop = Compact ? tc.columnGap : col.plateTop, plateBottom = Compact ? tc.columnGap : col.plateBottom;
            float turnBoxGap = Compact ? tc.columnGap : col.turnBoxGap, viewerGap = Compact ? tc.columnGap : col.viewerGap;
            float margin = columnMargin, inner = columnInner, bannerY = plateTop + plateHeight + turnBoxGap;
            float bannerHeight = Compact ? tc.turnBoxHeight : col.turnBoxHeight;
            float logButtonWidth = col.logButtonWidth, logButtonHeight = col.logButtonHeight;
            float youY = screenHeight - plateHeight - plateBottom;
            var left = Ui.Image(parent, "LeftPanel", Theme.panel).rectTransform.At(0, 0, columnWidth, screenHeight);
            foe = MakeLifePanel(left, plateTop, "OPPONENT");
            FoeLifePanel = foe.Label.transform.parent.gameObject.AddComponent<Clickable>();
            you = MakeLifePanel(left, youY, "YOU");

            // Turn box, one line: "TURN 3 · MAIN PHASE 1", or "TURN 3 · <name> · MAIN PHASE 1" when it is not the viewer's turn. The colour says which side.
            var banner = Ui.Box(left, "TurnBanner", Theme.bannerFill, Theme.focus, PanelKind.Glass, 0, 0, chamfer: true);   // (a banner keeps the cut corners)
            banner.rectTransform.At(margin, bannerY, inner, bannerHeight);
            turnBannerBorder = banner;
            this.left = left;
            turnTextWidth = inner - 12 - logButtonWidth - 16;
            turnLabel = Ui.Text(banner.transform, "Turn", "", TurnMaxSize, Theme.focus, Theme.bodyBold, TextAlignmentOptions.MidlineLeft);
            turnLabel.rectTransform.At(12, 4, turnTextWidth, bannerHeight - 8);
            turnLabel.overflowMode = TextOverflowModes.Truncate;   // (a name too long even at the smallest size wraps onto a second line; it is never cut with dots)

            // The LOG button in the turn box (the log opens over the board; closed at the start).
            ExpandLogButton = Ui.Button(banner.transform, "ExpandLog", "LOG", ButtonStyle.Flat, null, 18);
            ((RectTransform)ExpandLogButton.transform).At(inner - logButtonWidth - 8, (bannerHeight - logButtonHeight) / 2, logButtonWidth, logButtonHeight);
            logButtonLabel = ExpandLogButton.GetComponentInChildren<TextMeshProUGUI>();

            // The card viewer takes what the pieces leave: down to your life points.
            float replayRoom = ReplayBar ? ReplayBarHeight + viewerGap : 0;   // a replay's control bar takes its row above your life points
            float viewerY = bannerY + bannerHeight + viewerGap, viewerBottom = youY - viewerGap - replayRoom;
            // The DEV (or LAB) button sits at the right end of the top row of your life plate, clear of its caption ("TEAM 1 · YOU") and of the board.
            DevStrip = Ui.Rect(left, "DevStrip").At(margin + inner - DevStripWidth, youY, DevStripWidth, DevStripHeight);
            cardViewer = new CardViewerPanel(left, Compact, margin, viewerY, inner, viewerBottom - viewerY);
            if (ReplayBar) BuildReplayBar(left, margin, youY - viewerGap - ReplayBarHeight, inner);

            // The log: a scroll view over ALL the lines (Jad, 2026-10-19: it must show everything that happened). It opens at the newest line.
            logOverlay = Ui.Panel(parent, "LogOverlay", PanelKind.Glass).rectTransform.At(columnWidth + col.logX, col.logTop, col.logWidth, screenHeight - col.logBottom);   // right of the left panel
            var logViewport = Ui.Rect(logOverlay, "LogViewport").Fill(14);
            logViewport.gameObject.AddComponent<RectMask2D>();
            logFull = Ui.Text(logViewport, "Lines", "", 16, Theme.muted, Theme.bodyFont, TextAlignmentOptions.TopLeft);
            var linesRect = logFull.rectTransform;
            linesRect.anchorMin = new Vector2(0, 1);
            linesRect.anchorMax = new Vector2(1, 1);
            linesRect.pivot = new Vector2(0.5f, 1);
            linesRect.sizeDelta = Vector2.zero;
            logFull.overflowMode = TextOverflowModes.Overflow;
            logFull.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;   // as tall as its lines
            logScroll = logViewport.gameObject.AddComponent<ScrollRect>();
            logScroll.viewport = logViewport;
            logScroll.content = linesRect;
            logScroll.horizontal = false;
            logScroll.scrollSensitivity = 40;
            logOverlay.gameObject.SetActive(false);

            // ----- Phase bar: DP SP M1 BP M2 EP in one row across the top of the board (top-left; PlacePhaseBar moves it for 2v2) -----
            for (int i = 0; i < 6; i++)
                PhaseButtons[i] = MakePhaseButton(parent, i);
            PlacePhaseBar(BoardWidthFor(CanvasWidth));

            // ----- Gear button + menu (top-right of the board) -----
            GearButton = Ui.Button(parent, "GearButton", "", ButtonStyle.Secondary, null);
            GearButton.AsCancel(null);   // silent by itself: ToggleMenu plays confirm when the menu opens and cancel when it closes
            float gear = t.topBar.gearSize, gearHit = t.touch.gearHit;
            // The button is drawn gearSize wide; on touch it takes a tap in a square of gearHit (a finger is not a mouse). The margin keeps that whole
            // square on the screen on both.
            ((RectTransform)GearButton.transform).At(CanvasWidth - gear - (gearHit - gear) / 2, (gearHit - gear) / 2, gear, gear);
            if (Compact) GearButton.targetGraphic.raycastPadding = Vector4.one * -(gearHit - gear) / 2;
            var gearLabel = GearButton.GetComponentInChildren<TextMeshProUGUI>();
            gearLabel.gameObject.SetActive(false);
            float icon = gear * 0.6f;   // (the font has no gear glyph: UiSprites draws one)
            var gearIcon = Ui.Image(GearButton.transform, "Gear", Theme.focus, UiSprites.Gear());
            gearIcon.rectTransform.At((gear - icon) / 2, (gear - icon) / 2, icon, icon);
            gearIcon.raycastTarget = false;
            gearIcon.preserveAspect = true;

            Settings = new SettingsPanel(parent, "Menu");
            var menuSize = SettingsPanel.Size;
            menu = Settings.Root.At(CanvasWidth - menuSize.x - t.topBar.gearMargin, t.topBar.gearMenuTop, menuSize.x, menuSize.y);
            menu.gameObject.SetActive(false);

            // ----- The why-not toast: bottom-centre over the board, above your hand -----
            float boardCentre = columnWidth + BoardWidthFor(CanvasWidth) / 2;
            toast = Ui.Box(parent, "WhyNotToast", Theme.toastFill, Theme.danger);
            toast.rectTransform.At(boardCentre - col.toastWidth / 2, screenHeight - col.toastBottom, col.toastWidth, col.toastHeight);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastText = Ui.Text(toast.transform, "Text", "", 18, Theme.text, Theme.labelFont, TextAlignmentOptions.Center);
            toastText.rectTransform.Fill(10);
            toast.gameObject.SetActive(false);

            // ----- Surrender confirmation: asks before it does anything -----
            confirm = Ui.Image(parent, "SurrenderConfirm", Theme.Scrim(0.55f)).rectTransform.Fill();
            float dialogW = t.prompts.surrenderWidth, dialogH = t.prompts.surrenderHeight, buttonW = (dialogW - 2 * SurrenderMargin - SurrenderGap) / 2, buttonH = t.prompts.surrenderButtonHeight;
            var dialog = Ui.Box(confirm, "Dialog", Theme.panel, Theme.danger, PanelKind.Glass, 0, 1.35f).rectTransform.At(CanvasWidth / 2 - dialogW / 2, screenHeight / 2 - dialogH / 2 - SurrenderLift, dialogW, dialogH);
            var question = Ui.Text(dialog, "Question", "Surrender this duel?", 34, Theme.text, Theme.headingFont, TextAlignmentOptions.Center);
            question.rectTransform.At(0, 40, dialogW, 50);
            SurrenderYes = Ui.Button(dialog, "SurrenderYes", "Yes", ButtonStyle.Danger, null);
            ((RectTransform)SurrenderYes.transform).At(SurrenderMargin, dialogH - buttonH - SurrenderBottom, buttonW, buttonH);
            SurrenderCancel = Ui.Button(dialog, "SurrenderCancel", "Cancel", ButtonStyle.Secondary, null).AsCancel();
            ((RectTransform)SurrenderCancel.transform).At(SurrenderMargin + buttonW + SurrenderGap, dialogH - buttonH - SurrenderBottom, buttonW, buttonH);
            confirm.gameObject.SetActive(false);

        }

        // A life plate: a column wide, a number of lpDigitSize, a 2-unit letter spacing.
        private LifePanel MakeLifePanel(RectTransform parent, float y, string caption)
        {
            var colour = caption == "YOU" ? Theme.you : Theme.foe;
            float width = columnInner, numberY = plateHeight < TightPlate ? 20 : 22, barH = 6, barY = plateHeight - barH, numberH = barY - numberY - 2;   // (72 high: number 42, bar 66; a taller desktop plate gives the digits the room)
            var box = Ui.Rect(parent, "Life").At(columnMargin, y, width, plateHeight);
            box.gameObject.AddComponent<Image>().color = Color.clear;   // raycast target (direct attack click)
            var label = Ui.Text(box, "Label", caption, 12, colour, Theme.bodyBold);
            label.rectTransform.At(0, 0, width, 22);
            label.characterSpacing = 2;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var number = Ui.Text(box, "Number", "", 46, colour, Theme.displayFont);
            number.rectTransform.At(0, numberY, width, numberH);
            number.enabled = false;   // kept for its text and position; the split-flap digits below are what you see
            var flaps = new SplitFlapNumber(box, Theme.displayFont, lpDigitSize, Theme.panel, colour);
            flaps.Root.At(0, numberY, width, numberH);
            var barBack = Ui.Image(box, "BarBack", Theme.raised);
            barBack.rectTransform.At(0, barY, width, barH);
            var trail = Ui.Image(barBack.transform, "Trail", new Color(1, 1, 1, 0.4f));
            trail.rectTransform.Fill();
            var bar = Ui.Image(barBack.transform, "Bar", colour);
            bar.rectTransform.Fill();
            return new LifePanel { Label = label, Number = number, Bar = bar, Trail = trail, Flaps = flaps };
        }

        // Where the phase bar stands: top centre of the board.
        // boardWidth = the width of the board between the left column and the viewer.
        public void PlacePhaseBar(float boardWidth)
        {
            var bar = PhaseBarRect(boardWidth);
            for (int i = 0; i < PhaseButtons.Length; i++)
                ((RectTransform)PhaseButtons[i].transform).At(LeftWidth + bar.x + i * (ButtonW + ButtonGap), bar.y, ButtonW, ButtonH);   // (a layout pass, not a frame: the properties read the asset)
        }

        // A phase button: the abbreviation, and one object for each look it can have.
        private Button MakePhaseButton(RectTransform parent, int index)
        {
            float w = ButtonW, h = ButtonH, abbrSize = LayoutTuning.Current.topBar.phaseAbbrSize;
            var border = Ui.Image(parent, "Phase_" + PhaseAbbr[index], Theme.focus);
            border.rectTransform.sizeDelta = new Vector2(w, h);
            var button = border.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            border.gameObject.AddComponent<Clickable>().Clicked = () => { if (phaseClickable[index]) AudioLibrary.Play(AudioEvents.Confirm); };   // hovering is silent
            // The phase buttons are pills: the edge, the fill inside it and the glow round it are round-ended rectangles of one radius (half the height).
            float round = Mathf.Min(w, h) / 2;
            border.sprite = UiSprites.Solid(round);
            border.type = Image.Type.Sliced;
            var glow = Ui.Image(border.transform, "Glow", Color.clear, UiSprites.Solid(round + 5));
            glow.type = Image.Type.Sliced;
            glow.rectTransform.Fill(-5);
            glow.raycastTarget = false;
            glow.transform.SetAsFirstSibling();
            var fill = Ui.Image(border.transform, "Fill", Theme.panel, UiSprites.Solid(round - 2));
            fill.type = Image.Type.Sliced;
            fill.rectTransform.Fill(2);
            fill.raycastTarget = false;
            var abbr = Ui.Text(fill.transform, "Abbr", PhaseAbbr[index], abbrSize, Theme.focus, Theme.headingFont, TextAlignmentOptions.Center);
            abbr.rectTransform.At(0, 2, w - 4, 26);
            float captionSize = LayoutTuning.Current.topBar.captionSize;
            var caption = Ui.Text(fill.transform, "Caption", PhaseCaption[index], captionSize, Theme.focus, Theme.bodyBold, TextAlignmentOptions.Center);
            caption.rectTransform.At(0, 28, w - 4, h - 34);
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.characterSpacing = 0;
            caption.raycastTarget = false;
            var dashes = Ui.DashedBorder(border.transform, w, h, Theme.muted, round);
            dashes.gameObject.SetActive(false);
            phaseStyles[index] = new PhaseStyle { Border = border, Fill = fill, Glow = glow, Abbr = abbr, Caption = caption, Dashes = dashes.gameObject };
            return button;
        }

        // ---------------- Drawing ----------------

        // shownPhase = the phase the screen shows (it lags the engine for a moment during Standby).
        // interactive = false while the screen is catching up with the engine: nothing can be clicked.
        public void Refresh(IDuelState engine, Seat viewer, int startingLifePoints, Phase shownPhase, bool interactive)
        {
            startLife = startingLifePoints;
            foe.Team = engine.OpposingTeam(viewer.Team);   // the life points belong to the team, not to a seat
            you.Team = viewer.Team;
            foreach (var team in engine.Teams)
                if (!lives.ContainsKey(team))
                    lives[team] = new LifeAnim { Shown = team.LifePoints, Target = team.LifePoints, Trail = team.LifePoints };

            if (viewerTeam != viewer.Team)
            {
                viewerTeam = viewer.Team;
                DrawLog();
            }

            // 2v2: the two panels name their TEAM (the one at the screen's bottom is the viewer's); in 1v1 the captions stay "OPPONENT" and "YOU".
            bool tag = engine.IsTagDuel;
            foe.Label.text = tag ? $"TEAM {foe.Team.Index + 1} · FOES" : "OPPONENT";
            you.Label.text = tag ? $"TEAM {you.Team.Index + 1} · YOU" : "YOU";

            bool yourTurn = engine.ActiveSeat == viewer;
            bool ownTeamTurn = engine.ActiveSeat.Team == viewer.Team;   // the colours follow the team; in 1v1 this is the same as yourTurn
            string phaseName = DuelEngine.PhaseName(shownPhase).ToUpperInvariant();
            turnLabel.text = yourTurn ? $"TURN {engine.TurnNumber} · {phaseName}" : $"TURN {engine.TurnNumber} · {TurnName(engine.ActiveSeat)} · {phaseName}";
            FitTurnText();
            turnLabel.color = turnBannerBorder.color = ownTeamTurn ? Theme.focus : Theme.foe;   // the side is the colour: orange yours, teal theirs

            // Phase column: past or automatic = dimmed, current = filled, legal = outlined, not allowed = dashed.
            for (int i = 0; i < 6; i++)
            {
                var phase = (Phase)i;
                var style = phaseStyles[i];
                bool current = phase == shownPhase;
                bool legal = yourTurn && interactive && engine.CanGoToPhase(phase, out _);
                phaseClickable[i] = legal;
                bool past = phase < shownPhase;
                bool automatic = phase == Phase.Draw || phase == Phase.Standby;
                var accent = ownTeamTurn ? Theme.focus : Theme.foe;

                var look = PhaseLook(current, legal, past, automatic, yourTurn, Theme, accent);
                style.Border.color = look.Edge;
                style.Fill.color = look.Fill;
                style.Abbr.color = style.Caption.color = look.Label;
                style.Glow.color = look.Glow > 0 ? new Color(accent.r, accent.g, accent.b, look.Glow) : Color.clear;
                style.Dashes.SetActive(look.Dashed);
            }
        }

        // The largest size (18 to 22 units) that keeps the turn line on one line; at 18 a longer line wraps instead of being cut.
        private void FitTurnText()
        {
            turnLabel.fontSize = TurnMaxSize;
            float oneLine = turnLabel.GetPreferredValues(turnLabel.text, 100000, 0).x;
            turnLabel.fontSize = oneLine <= turnTextWidth ? TurnMaxSize : Mathf.Clamp(Mathf.Floor(TurnMaxSize * turnTextWidth / oneLine * 2) / 2, UiTheme.MinTextSize, TurnMaxSize);
        }

        // The engine changed a team's life points (called when its message is handled): the number rolls to it.
        public void SetLife(Team team, int lifePoints)
        {
            if (!lives.TryGetValue(team, out var life))
                lives[team] = life = new LifeAnim { Shown = lifePoints, Trail = lifePoints };
            life.Target = lifePoints;
            life.Hold = 0.5f;   // the pale trail waits a moment before it drains
        }

        // Where a team's life points are on screen (for floating numbers): the viewer's team has the "you" panel, the other team the "foe" one.
        public Vector3 LifeCentre(Team team)
        {
            var rect = (team == you.Team ? you : foe).Number.rectTransform;
            return rect.TransformPoint(rect.rect.center);
        }

        // Every frame: roll the LP numbers, drain the trailing bars, pulse red under 1,000.
        private void DrawLifeFrame(LifePanel panel, Color colour, float dt)
        {
            if (panel.Team == null || !lives.TryGetValue(panel.Team, out var life)) return;

            float speed = Mathf.Max(300f, Mathf.Abs(life.Target - life.Shown) * 4f) * LifeRollSpeed;
            life.Shown = Mathf.MoveTowards(life.Shown, life.Target, speed * dt);
            if (life.Trail < life.Shown) life.Trail = life.Shown;   // gains show at once
            else if (life.Hold > 0) life.Hold -= dt;
            else life.Trail = Mathf.MoveTowards(life.Trail, life.Shown, startLife * 0.3f * LifeRollSpeed * dt);

            int lp = Mathf.RoundToInt(life.Shown);
            bool critical = lp < 1000;
            var shown = colour;
            if (critical)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);   // red pulse under 1,000
                shown = Color.Lerp(Theme.critical, Color.Lerp(Theme.critical, Theme.text, 0.6f), pulse);
            }
            if (lp != panel.NumberLp)   // (the text is made when the number changes, not every frame)
            {
                panel.Number.text = Ui.Format(lp);
                panel.NumberLp = lp;
            }
            panel.Number.color = shown;
            // The flaps go to the engine's number straight away and flip through the digits themselves; a different team (the hot-seat board
            // turned round) is shown at once, without flipping.
            SplitFlapNumber.Speed = LifeRollSpeed;
            int target = Mathf.RoundToInt(life.Target);
            if (panel.FlapTeam != panel.Team || panel.FlapValue != target)
            {
                panel.Flaps.Show(target, snap: panel.FlapTeam != panel.Team);
                panel.FlapTeam = panel.Team;
                panel.FlapValue = target;
            }
            panel.Flaps.SetColour(shown);
            panel.Bar.color = shown;
            panel.Bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(life.Shown / startLife), 1);
            panel.Trail.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(life.Trail / startLife), 1);
        }

        // ---------------- Card viewer ----------------

        // Fills the viewer. null empties it (hot-seat hand-over: the next player must not see what the previous one hovered). On a phone the viewer is always
        // there (a tap on a card or a zone fills it), and no list or question ever covers it: they stay inside the board's width.
        public void ShowInViewer(ViewerInfo info) => cardViewer.Show(info);

        // The phone's viewer, for the layout tests.
        public RectTransform ViewerRoot => cardViewer.Root;

        // ---------------- Menu, toast, log ----------------

        public void ToggleMenu()
        {
            bool open = !menu.gameObject.activeSelf;
            AudioLibrary.Play(open ? AudioEvents.Confirm : AudioEvents.Cancel);
            menu.gameObject.SetActive(open);
            if (open) ScreenTransition.In(menu);
        }

        public void CloseMenu()
        {
            if (menu.gameObject.activeSelf) AudioLibrary.Play(AudioEvents.Cancel);   // closing an open menu (a click elsewhere also closes it)
            menu.gameObject.SetActive(false);
        }
        public void ShowSurrenderConfirm(bool show) => confirm.gameObject.SetActive(show);

        public void SetLogVisible(bool visible)
        {
            logVisible = visible;
            ApplyLogVisibility();
        }

        public void SetLogExpanded(bool expanded)
        {
            logExpanded = expanded;
            logButtonLabel.text = expanded ? "HIDE" : "LOG";
            ApplyLogVisibility();
        }

        public bool LogExpanded => logExpanded;

        private void ApplyLogVisibility()
        {
            ExpandLogButton.gameObject.SetActive(logVisible);
            logOverlay.gameObject.SetActive(logVisible && logExpanded);
            if (logVisible && logExpanded && logScroll != null)
            {
                logOverlay.SetAsLastSibling();   // over the board, its hands and its cards
                Canvas.ForceUpdateCanvases();
                logScroll.verticalNormalizedPosition = 0;   // opens at the newest line
            }
        }

        // The red toast (also copied to the log). The heading and sound can differ: "an effect was negated" is not the player's mistake.
        public void Toast(string reason, string heading = "Can't do that:", string sound = AudioEvents.ErrorCannot, bool log = true)
        {
            toastText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(Theme.danger)}><b>{heading}</b></color> {reason}";
            if (toastSequence.isAlive) toastSequence.Stop();   // a second toast takes the place (and the time) of the first
            float motion = CardFeel.MotionScale;
            toastGroup.alpha = motion > 0 ? 0 : 1;   // Instant: no fade, but it still goes when its time is over
            toast.gameObject.SetActive(true);
            var sequence = Sequence.Create(useUnscaledTime: true);
            if (motion > 0) sequence.Chain(Tween.Alpha(toastGroup, 1f, ToastFadeIn * motion, Ease.OutCubic));
            sequence.ChainDelay(ToastSeconds);
            if (motion > 0) sequence.Chain(Tween.Alpha(toastGroup, 0f, ToastFadeOut * motion, Ease.InCubic));
            toastSequence = sequence.OnComplete(this, static hud => hud.toast.gameObject.SetActive(false));
            AudioLibrary.Play(sound);
            if (log) Log(reason, Theme.danger);
        }

        public bool ToastVisible => toast.gameObject.activeSelf;
        public float ToastAlpha => toastGroup.alpha;
        public void FinishToast() { if (toastSequence.isAlive) toastSequence.Complete(); }   // (a screen that is built again; the tests)

        public void Tick(float dt)
        {
            DrawLifeFrame(foe, Theme.foe, dt);
            DrawLifeFrame(you, Theme.you, dt);
        }

        // A line about a team is coloured "you" or "foe" for whoever is viewing right now,
        // so the colours stay right after the hot-seat board flips. Other lines keep a fixed colour.
        public void Log(string line, Team about) => AddLine(LogLine.Plain(line), about, Color.white);
        public void Log(LogLine line, Team about) => AddLine(line, about, Color.white);   // a line that names a hidden card: each team reads its own wording (LogText)
        public void Log(string line, Color colour) => AddLine(LogLine.Plain(line), null, colour);

        private void AddLine(LogLine line, Team about, Color colour)
        {
            log.Add((line, about, colour));
            if (log.Count > LogLines) log.RemoveAt(0);
            DrawLog();
        }

        private void DrawLog()
        {
            string Format(IEnumerable<(LogLine line, Team about, Color colour)> lines) => string.Join("\n", lines.Select(entry =>
            {
                var colour = entry.about == null ? entry.colour : entry.about == viewerTeam ? Theme.you : Theme.foe;
                return $"<color=#{ColorUtility.ToHtmlStringRGB(colour)}>{entry.line.For(viewerTeam)}</color>";
            }));
            var shown = log.Where(entry => !string.IsNullOrEmpty(entry.line.For(viewerTeam))).ToList();
            // A reader who has scrolled up keeps their place; otherwise the log stays at the newest line.
            bool atBottom = logScroll == null || logScroll.verticalNormalizedPosition <= 0.02f;
            logFull.text = Format(shown);
            if (atBottom && logScroll != null && logOverlay.gameObject.activeInHierarchy)
            {
                Canvas.ForceUpdateCanvases();
                logScroll.verticalNormalizedPosition = 0;
            }
        }
    }
}
