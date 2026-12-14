using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace DuelChaos.View
{
    // Marks a field that is a text size / a tap target in canvas units: the Inspector warns below 18 / 48 (warning only).
    // (plain attributes, not PropertyAttributes: a field has one drawer, and Range owns it; only the custom Inspector reads these)
    [AttributeUsage(AttributeTargets.Field)] public sealed class TextSizeAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class TapSizeAttribute : Attribute { }

    // THE one place for the design sizes of the UI: widths, heights, gaps, ratios, the type steps and the touch sizes, in canvas
    // units of the 1280 x 720 reference (the main menu, deck builder and Settings pages in dp or design units times their K). One set of values for PC and phone,
    // and a small Touch group. The defaults are the values the layout had before this asset existed, so a fresh instance (and a missing asset) changes nothing.
    // Colours, glow, glass and the board tilt stay in UiTheme (the STYLE tuner); motion stays in the effects code.
    //
    // The layout code reads `LayoutTuning.Current` ONCE at the start of a layout pass and keeps the numbers (never per frame). A value that cannot fit the screen
    // is shrunk by the layout itself (safe area first, then no overlap, then the zone limits); the Inspector shows that effective value beside the field.
    // Editing the asset while the game runs raises Version: the duel and the menus rebuild once the screen is idle (DuelController / MenuScreen).
    [CreateAssetMenu(menuName = "DuelChaos/Layout Tuning")]
    public sealed class LayoutTuning : ScriptableObject
    {
        public const string ResourceName = "LayoutTuning";

        [Header("Board: zones, piles, Field slots")] public BoardGroup board = new BoardGroup();
        [Header("Hands")] public HandGroup hand = new HandGroup();
        [Header("Left column: LP, turn box, card viewer, log, toast")] public LeftColumnGroup leftColumn = new LeftColumnGroup();
        [Header("Top bar: phase buttons, gear")] public TopBarGroup topBar = new TopBarGroup();
        [Header("Prompts, action menu, pile browser")] public PromptGroup prompts = new PromptGroup();
        [Header("Menu pages (shared): title, buttons, gaps")] public MenuGroup menus = new MenuGroup();
        [Header("Main menu (dp, times K)")] public MainMenuGroup mainMenu = new MainMenuGroup();
        [Header("Play page")] public PlayGroup play = new PlayGroup();
        [Header("Settings")] public SettingsGroup settings = new SettingsGroup();
        [Header("Lobby, deck pick, end screen")] public LobbyGroup lobby = new LobbyGroup();
        [Header("Deck builder (design units, times K)")] public DeckBuilderGroup deckBuilder = new DeckBuilderGroup();
        [Header("Replays screen (design units, times K)")] public ReplayGroup replay = new ReplayGroup();
        [Header("Type scale")] public TextGroup text = new TextGroup();
        [Header("Touch (Compact) only")] public TouchGroup touch = new TouchGroup();
        [Header("Desktop (mouse) only: its own reference, left column and wide card viewer")] public DesktopGroup desktop = new DesktopGroup();

        // ---- access -----------------------------------------------------------------------------------------------------------------------------------

        private static LayoutTuning current;
        private static bool loaded;

        // Raised by OnValidate (Editor, playing): a screen built with another Version rebuilds itself when it is idle.
        public static int Version { get; private set; }
        public static float ChangedAt { get; private set; }

        // Tests put a tuning here and take it away again (null = the asset, else the defaults).
        public static LayoutTuning Override;

        public static LayoutTuning Current
        {
            get
            {
                if (Override != null) return Override;
                if (loaded && current != null) return current;
                loaded = true;
                current = Resources.Load<LayoutTuning>(ResourceName);
                if (current == null) current = CreateInstance<LayoutTuning>();   // the defaults: no asset, no change
                return current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { current = null; loaded = false; Override = null; Version = 0; Effective.Clear(); }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!Application.isPlaying) return;
            Version++;
            ChangedAt = Time.realtimeSinceStartup;
        }
#endif

        // The value a layout used for a field after its own fitting (what the Inspector shows read-only). Editor only: compiled out of a build. The keys are
        // string literals ("board.zoneWidth"), so nothing is allocated after the first pass.
        public static readonly Dictionary<string, float> Effective = new Dictionary<string, float>(32);

        [Conditional("UNITY_EDITOR")]
        public static void Report(string key, float value) => Effective[key] = value;

        // ---- groups -----------------------------------------------------------------------------------------------------------------------------------

        [Serializable]
        public class BoardGroup
        {
            [Tooltip("Gap between two columns of zones")] [Range(0, 40)] public float columnGap = 6;
            [Tooltip("Gap between the two blocks of a team (2v2)")] [Range(0, 60)] public float blockGap = 16;
            [Tooltip("Gap between the Monster row and the Spell / Trap row")] [Range(0, 40)] public float rowGap = 6;
            [Tooltip("Smallest gap between the two teams (the empty centre line)")] [Range(0, 80)] public float centreGap = 16;
            [Tooltip("Gap between pile chips, and between a chip and a zone")] [Range(0, 40)] public float chipGap = 6;
            [Tooltip("Margin at the edge of the board")] [Range(0, 40)] public float margin = 8;
            [Tooltip("Smallest zone width. If the board is too small for it the safe area wins")] [Range(20, 200)] public float minZoneWidth = 40;
            [Tooltip("Largest zone width. The room left over goes to the centre line")] [Range(60, 600)] public float maxZoneWidth = 400;
            [Tooltip("Share of the spare height that goes into the centre line")] [Range(0, 1)] public float centreSpareShare = 0.5f;
            [Tooltip("Share of the spare height above the top row")] [Range(0, 0.5f)] public float topSpareShare = 0.25f;
            [Tooltip("Width of a player's pile column (DK, EX, FZ, GY, BN)")] [Range(32, 160)] public float chipWidth = 38;   // as narrow as "DK" / "60" at 18 units allow (Jad, 2026-11-22: more room for the board)
            [Tooltip("Pile chip height as drawn: two lines (label over count). Touch takes a tap in Touch > Min tap around it where there is room")] [Range(24, 120)] public float chipHeight = 44;
            [Tooltip("Gap between the phase bar and the hands beside it")] [Range(0, 40)] public float fieldSlotGap = 8;
            [Tooltip("The air under the phase bar")] [Range(0, 40)] public float fieldClearance = 10;
            [Tooltip("Zone caption (DECK, FIELD...) size; shrinks with a small zone")] [Range(10, 40)] public float captionSize = 15;
            [Tooltip("The glowing border round the player on turn: how far it reaches past the zones")] [Range(0, 30)] public float activeBorderPad = 6;
            [Tooltip("Scale of a card in defence position")] [Range(0.1f, 1)] public float defenceScale = 0.3f * 1.12f;
            [Tooltip("Scale of a card flying into the Graveyard")] [Range(0.05f, 1)] public float graveCardScale = 0.15f;
        }

        [Serializable]
        public class HandGroup
        {
            [Tooltip("Your hand: card width")] [Range(40, 240)] public float viewerCardWidth = 96;
            [Tooltip("Your hand: card height")] [Range(60, 340)] public float viewerCardHeight = 140;
            [Tooltip("Your hand: distance between two cards")] [Range(10, 200)] public float viewerPitch = 62;
            [Tooltip("Your hand: the widest it may be")] [Range(200, 2400)] public float viewerMaxWidth = 1100;
            [Tooltip("Share of your hand that shows above the bottom edge")] [Range(0.1f, 1)] public float viewerShown = 0.5f;
            [Tooltip("Other hands: card width")] [Range(30, 200)] public float otherCardWidth = 82;
            [Tooltip("Other hands: card height")] [Range(40, 300)] public float otherCardHeight = 120;
            [Tooltip("Other hands: distance between two cards")] [Range(10, 160)] public float otherPitch = 56;
            [Tooltip("Other hands: the widest one may be")] [Range(60, 800)] public float otherMaxWidth = 200;
            [Tooltip("Share of another hand that shows below the top edge")] [Range(0.1f, 1)] public float otherShown = 0.5f;
            [Tooltip("2v2: cards that must fit across one block")] [Range(3, 10)] public int handsAcross = 6;
            [Tooltip("1v1: width of the opponent's hand")] [Range(60, 800)] public float foeHandWidth = 250;
            [Tooltip("1v1: the opponent's hand never starts left of this")] [Range(0, 400)] public float foeHandMinX = 120;
            [Tooltip("1v1: the opponent's hand centre as a share of the board width")] [Range(0, 0.6f)] public float foeHandXShare = 0.18f;
            [Tooltip("Free space between the pile row and the tops of your hand cards")] [Range(0, 100)] public float handGap = 28;
            [Tooltip("Gap between a hand and the Field slot beside it")] [Range(0, 60)] public float handClearance = 12;
            [Tooltip("A hand card under the pointer grows to this scale")] [Range(1, 2)] public float raisedScale = 1.35f;
            [Tooltip("A raised hand card stays this far from the bottom edge")] [Range(0, 40)] public float raisedBottomGap = 8;
            [Tooltip("Fan: angle between two neighbouring cards")] [Range(0, 10)] public float fanStep = 3;
            [Tooltip("Fan: largest angle of an end card")] [Range(0, 30)] public float fanMax = 9;
            [Tooltip("A raised hand card tilts this many degrees towards the pointer (mouse)")] [Range(0, 20)] public float pointerTilt = 7;
        }

        [Serializable]
        public class LeftColumnGroup
        {
            [Tooltip("Width of the left column: the board starts here")] [Range(160, 600)] public float width = 300;
            [Tooltip("Margin at the sides of the column")] [Range(0, 40)] public float margin = 12;
            [Tooltip("Distance of the opponent's plate from the top")] [Range(0, 40)] public float plateTop = 12;
            [Tooltip("Distance of your plate from the bottom")] [Range(0, 40)] public float plateBottom = 8;
            [Tooltip("Height of the turn box (one line) on a desktop (Compact: Touch > Turn box height)")] [Range(48, 200)] public float turnBoxHeight = 60;
            [Tooltip("Gap between the plate and the turn box")] [Range(0, 40)] public float turnBoxGap = 6;
            [Tooltip("Gap between the turn box and the card viewer, and the viewer and your plate")] [Range(0, 40)] public float viewerGap = 10;
            [Tooltip("LOG button width")] [TapSize] [Range(40, 160)] public float logButtonWidth = 64;
            [Tooltip("LOG button height")] [TapSize] [Range(40, 120)] public float logButtonHeight = 52;
            [Tooltip("Card viewer: padding at the sides")] [Range(0, 40)] public float viewerPad = 14;
            [Tooltip("Card viewer: width of the art as a share of the panel")] [Range(0.3f, 0.9f)] public float viewerArtShare = 0.62f;
            [Tooltip("Card viewer: top of the art box")] [Range(100, 300)] public float viewerArtTop = 162;
            [Tooltip("Card viewer: tallest ATK / DEF box")] [Range(30, 120)] public float viewerStatMax = 60;
            [Tooltip("Card viewer: type and attribute icon size")] [Range(20, 80)] public float viewerIcon = 40;
            [Tooltip("Size of the life point digits on a desktop (Compact: Touch > LP digit size)")] [TextSize] [Range(18, 80)] public float lpDigitSize = 34;
            [Tooltip("Expanded log: distance from the board's left edge")] [Range(0, 100)] public float logX = 16;
            [Tooltip("Expanded log: distance from the top")] [Range(0, 200)] public float logTop = 70;
            [Tooltip("Expanded log: width")] [Range(200, 1200)] public float logWidth = 480;
            [Tooltip("Expanded log: distance from the bottom")] [Range(0, 400)] public float logBottom = 180;
            [Tooltip("\"Can't do that\" toast: width")] [Range(200, 1200)] public float toastWidth = 600;
            [Tooltip("\"Can't do that\" toast: height")] [Range(40, 120)] public float toastHeight = 64;
            [Tooltip("\"Can't do that\" toast: distance from the bottom")] [Range(0, 400)] public float toastBottom = 200;
        }

        [Serializable]
        public class TopBarGroup
        {
            [Tooltip("Phase button width")] [TapSize] [Range(40, 120)] public float phaseButtonWidth = 88;
            [Tooltip("Phase button height")] [TapSize] [Range(40, 120)] public float phaseButtonHeight = 56;
            [Tooltip("Gap between phase buttons")] [Range(0, 30)] public float phaseGap = 8;
            [Tooltip("Distance of the phase bar from the top edge")] [Range(0, 40)] public float phaseBarY = 6;
            [Tooltip("Phase abbreviation size (DP, SP, M1...)")] [TextSize] [Range(16, 44)] public float phaseAbbrSize = 22;
            [Tooltip("Phase caption size under the abbreviation (DRAW, STANDBY...): the only text allowed under 18")] [Range(14, 18)] public float captionSize = 14;
            [Tooltip("The gear button, as drawn")] [Range(24, 80)] public float gearSize = 40;
            [Tooltip("Gear distance from the top and right edge")] [Range(0, 40)] public float gearMargin = 12;
            [Tooltip("Gear menu: distance from the top")] [Range(40, 200)] public float gearMenuTop = 78;
        }

        [Serializable]
        public class PromptGroup
        {
            [Tooltip("Chain window width")] [Range(300, 900)] public float dockedWidth = 520;
            [Tooltip("Small Yes / No box width")] [Range(300, 900)] public float smallWidth = 480;
            [Tooltip("Prompt bar: the widest it may be")] [Range(400, 2000)] public float barWidth = 1100;
            [Tooltip("Prompt bar height")] [TapSize] [Range(48, 140)] public float barHeight = 72;
            [Tooltip("Prompt bar distance from the bottom edge")] [Range(0, 60)] public float barMargin = 10;
            [Tooltip("Card drawer: the tallest it may be")] [Range(200, 800)] public float drawerMaxHeight = 378;
            [Tooltip("Card drawer: share of the screen height")] [Range(0.2f, 0.7f)] public float drawerFraction = 0.35f;
            [Tooltip("Height of an option button")] [TapSize] [Range(48, 120)] public float optionRow = 58;
            [Tooltip("Card action menu: width")] [Range(120, 400)] public float actionMenuWidth = 200;
            [Tooltip("Card action menu: row height with a mouse (touch has its own)")] [TapSize] [Range(32, 96)] public float actionMenuRow = 48;
            [Tooltip("Pile browser: widest panel")] [Range(600, 2400)] public float pileWidth = 1500;
            [Tooltip("Pile browser: tallest panel")] [Range(300, 900)] public float pileHeight = 440;
            [Tooltip("Pile browser: card width")] [Range(80, 360)] public float pileCardWidth = 180;
            [Tooltip("Pile browser: card height")] [Range(120, 520)] public float pileCardHeight = 262;
            [Tooltip("Pile browser: gap between cards")] [Range(0, 60)] public float pileGap = 16;
            [Tooltip("Surrender dialog: width")] [Range(300, 900)] public float surrenderWidth = 520;
            [Tooltip("Surrender dialog: height")] [Range(160, 500)] public float surrenderHeight = 220;
            [Tooltip("Surrender dialog: Yes / Cancel button height")] [TapSize] [Range(48, 120)] public float surrenderButtonHeight = 56;
            [Tooltip("Pile browser: tab height")] [TapSize] [Range(32, 96)] public float pileTab = 48;
        }

        [Serializable]
        public class MenuGroup
        {
            [Tooltip("Screen title size")] [TextSize] [Range(18, 80)] public float titleSize = 30;
            [Tooltip("Body text size")] [TextSize] [Range(16, 48)] public float bodySize = 18;
            [Tooltip("Note text size")] [TextSize] [Range(16, 48)] public float noteSize = 18;
            [Tooltip("Button label size")] [TextSize] [Range(16, 48)] public float buttonLabelSize = 22;
            [Tooltip("Heading size inside a screen")] [TextSize] [Range(16, 60)] public float headingSize = 22;
            [Tooltip("Input field text size")] [TextSize] [Range(16, 48)] public float fieldSize = 22;
            [Tooltip("Card / section heading size")] [TextSize] [Range(16, 60)] public float sectionSize = 22;
            [Tooltip("Standard button width")] [Range(120, 800)] public float buttonWidth = 360;
            [Tooltip("Standard button height")] [TapSize] [Range(40, 140)] public float buttonHeight = 64;
            [Tooltip("Gap between blocks")] [Range(0, 60)] public float gap = 12;
            [Tooltip("Gap between two columns of buttons")] [Range(0, 80)] public float columnGap = 24;
            [Tooltip("Padding of a panel and inset of a screen")] [Range(0, 80)] public float padding = 24;
            [Tooltip("Line height as a multiple of the text size")] [Range(1, 2)] public float lineHeight = 1.3f;
        }

        [Serializable]
        public class MainMenuGroup
        {
            [Tooltip("Entry width (landscape)")] [Range(200, 1200)] public float entryWidth = 600;
            [Tooltip("Entry width (portrait)")] [Range(200, 800)] public float entryWidthPortrait = 342;
            [Tooltip("Entry height (landscape); the layout shrinks it to fit")] [TapSize] [Range(40, 160)] public float entryHeight = 64;
            [Tooltip("Entry height (portrait)")] [TapSize] [Range(40, 200)] public float entryHeightPortrait = 84;
            [Tooltip("The least an entry may shrink to")] [TapSize] [Range(32, 100)] public float minEntryHeight = 48;
            [Tooltip("Gap between entries")] [Range(0, 40)] public float entryGap = 12;
            [Tooltip("Gap between the slim dev entries")] [Range(0, 30)] public float devGap = 8;
            [Tooltip("Height of a dev entry (dev builds only)")] [Range(32, 100)] public float devHeight = 40;
            [Tooltip("Wordmark size (landscape); stepped down to fit its column")] [TextSize] [Range(22, 140)] public float wordmark = 56;
            [Tooltip("Wordmark size (portrait)")] [TextSize] [Range(22, 140)] public float wordmarkPortrait = 44;
            [Tooltip("Width of the logo column")] [Range(200, 900)] public float logoColumn = 520;
            [Tooltip("Distance of the logo from the top")] [Range(0, 100)] public float top = 28;
            [Tooltip("Gap between the logo and the list")] [Range(0, 80)] public float listGap = 24;
            [Tooltip("Footer height (landscape)")] [Range(20, 100)] public float footerHeight = 44;
            [Tooltip("Footer height (portrait)")] [Range(20, 120)] public float footerHeightPortrait = 56;
            [Tooltip("Entry title size")] [TextSize] [Range(16, 60)] public float entryTitleSize = 28;
            [Tooltip("Entry description size in dp (the layout never goes under 18 units)")] [Range(12, 40)] public float descriptionSize = 14;
            [Tooltip("Left margin of the column")] [Range(0, 200)] public float leftMargin = 40;
            [Tooltip("Largest factor the whole column (logo, entries, text) grows by when the screen has room")] [Range(1, 2)] public float pageScaleMax = 1.35f;
            [Tooltip("The column may take this share of the screen width; the board art gets the rest")] [Range(0.3f, 0.8f)] public float columnShare = 0.55f;
            [Tooltip("Line width of the board art in dp")] [Range(1, 8)] public float boardLine = 3;
            [Tooltip("Seconds the board mesh (the zone fills, the tilt) takes to change state: the far layer, the slowest")] [Range(0.3f, 0.6f)] public float boardSeconds = 0.55f;
            [Tooltip("Seconds the board's lines take to change state (a little faster than the mesh: the depth parallax)")] [Range(0.3f, 0.6f)] public float linesSeconds = 0.42f;
            [Tooltip("Seconds the hand layer takes to change state: the near layer, the fastest")] [Range(0.3f, 0.6f)] public float handSeconds = 0.32f;
            [Tooltip("How far a state change overshoots its end before it settles (0 = no overshoot, 1.7 = the classic back ease, about 10%)")] [Range(0, 2.5f)] public float overshoot = 1.2f;
            [Tooltip("Seconds between one zone (or hand card) and the next as they fill in and deal")] [Range(0.02f, 0.1f)] public float staggerSeconds = 0.05f;
            [Tooltip("Pieces in the ember burst at a lit entry (halved on touch); 0 = no burst")] [Range(0, 24)] public int emberCount = 14;
            [Tooltip("Seconds the ember burst lasts, then it is gone")] [Range(0.2f, 0.6f)] public float emberSeconds = 0.6f;
            [Tooltip("How far the embers fly, in dp")] [Range(20, 300)] public float emberReach = 110;
            [Tooltip("Size of one ember in dp")] [Range(2, 10)] public float emberSize = 4;
            [Tooltip("How much the board grows toward the viewer as a page opens (1 = no zoom)")] [Range(1, 1.5f)] public float pageZoom = 1.2f;
            [Tooltip("Seconds of that zoom; the page itself is never delayed")] [Range(0.1f, 0.5f)] public float pageZoomSeconds = 0.3f;
        }

        [Serializable]
        public class PlayGroup
        {
            [Tooltip("Gap between rows")] [Range(0, 40)] public float rowGap = 8;
            [Tooltip("Padding inside HOST and JOIN cards")] [Range(0, 60)] public float cardPad = 16;
            [Tooltip("LAN / Online switch width")] [Range(120, 600)] public float switchWidth = 260;
            [Tooltip("Name field width")] [Range(120, 800)] public float nameFieldWidth = 320;
            [Tooltip("Gap under the top row")] [Range(0, 60)] public float topGap = 12;
            [Tooltip("Both cards stand side by side when each can be this wide")] [Range(240, 900)] public float cardMinWidth = 440;
            [Tooltip("Back button width")] [Range(80, 300)] public float backWidth = 140;
            [Tooltip("Title width")] [Range(40, 300)] public float titleWidth = 96;
            [Tooltip("\"Name\" label width")] [Range(40, 300)] public float labelWidth = 120;
            [Tooltip("Join button width")] [Range(60, 300)] public float joinWidth = 120;
            [Tooltip("JOIN card: \"Port\" label width")] [Range(30, 200)] public float portLabelWidth = 48;
            [Tooltip("JOIN card: port field width")] [Range(60, 300)] public float portFieldWidth = 104;
            [Tooltip("\"Game\" label width")] [Range(40, 300)] public float gameLabelWidth = 90;
            [Tooltip("Advanced button width")] [Range(80, 400)] public float advancedWidth = 200;
            [Tooltip("Online settings button width")] [Range(80, 500)] public float settingsWidth = 240;
            [Tooltip("Height of the top row and of the bars (Back, title, switch, name)")] [TapSize] [Range(48, 120)] public float barHeight = 64;
            [Tooltip("Rows of games found that show")] [Range(1, 6)] public int foundShown = 3;
            [Tooltip("Largest factor the page grows by when the screen has room (rows, gaps, text, buttons)")] [Range(1, 2)] public float pageScaleMax = 1.35f;
        }

        [Serializable]
        public class SettingsGroup
        {
            [Tooltip("Row height")] [TapSize] [Range(40, 120)] public float rowHeight = 56;
            [Tooltip("Row label size")] [TextSize] [Range(16, 48)] public float labelSize = 22;
            [Tooltip("Gap between rows")] [Range(0, 40)] public float rowGap = 8;
            [Tooltip("Gap before Reset")] [Range(0, 80)] public float sectionGap = 24;
            [Tooltip("Scrollbar: the grab area")] [TapSize] [Range(24, 100)] public float barGrab = 48;
            [Tooltip("Scrollbar: the thumb")] [Range(4, 40)] public float barVisual = 16;
            [Tooltip("Scrollbar: inset from the edge")] [Range(0, 20)] public float barMargin = 4;
            [Tooltip("Category rail width")] [Range(120, 500)] public float railWidth = 220;
            [Tooltip("Gap between the rail and the rows")] [Range(0, 60)] public float railGap = 16;
            [Tooltip("The widest the rows' panel may get (page units); the rail and the panel sit centred in the room that is left")] [Range(500, 1400)] public float contentMaxWidth = 900;
            [Tooltip("Rail button height")] [TapSize] [Range(40, 120)] public float railButton = 64;
            [Tooltip("Top bar height (Back, title)")] [Range(40, 120)] public float topBar = 56;
            [Tooltip("Back button width")] [Range(80, 300)] public float backWidth = 160;
            [Tooltip("Share of a row for the value (the label gets the rest)")] [Range(0.2f, 0.7f)] public float valueShare = 0.38f;
            [Tooltip("Gear menu: row width")] [Range(160, 500)] public float panelRow = 300;
            [Tooltip("Gear menu: row height")] [TapSize] [Range(40, 120)] public float panelRowHeight = 64;
            [Tooltip("Gear menu: gap between rows")] [Range(0, 30)] public float panelRowGap = 8;
            [Tooltip("Gear menu: gap between its two columns")] [Range(0, 40)] public float panelColumnGap = 12;
            [Tooltip("Gear menu: slider label height")] [Range(16, 60)] public float panelLabelHeight = 24;
            [Tooltip("Gear menu: padding")] [Range(0, 30)] public float panelPad = 8;
            [Tooltip("Narrowest a settings row may get when the page is scaled up (in page units: a value such as the relay host still fits)")] [Range(400, 1400)] public float minRowWidth = 840;
            [Tooltip("Largest factor the Settings page grows by when the screen has room (rail, rows, text)")] [Range(1, 2)] public float pageScaleMax = 1.35f;
        }

        [Serializable]
        public class LobbyGroup
        {
            [Tooltip("Height of a chair in the room")] [Range(48, 160)] public float chairHeight = 84;
            [Tooltip("Width of the 1v1 / 2v2 buttons")] [Range(48, 200)] public float modeButton = 88;
            [Tooltip("Leave button width")] [Range(60, 300)] public float leaveWidth = 128;
            [Tooltip("Deck list: row height")] [TapSize] [Range(48, 140)] public float pickRowHeight = 76;
            [Tooltip("Deck list: gap between rows")] [Range(0, 30)] public float pickRowGap = 6;
            [Tooltip("Largest factor a column page (deck pick, room, end screen) grows by when the screen has room")] [Range(1, 2)] public float pageScaleMax = 1.35f;
        }

        [Serializable]
        public class DeckBuilderGroup
        {
            [Tooltip("Margin at the screen edge")] [Range(0, 40)] public float margin = 12;
            [Tooltip("Gap between the panels")] [Range(0, 40)] public float panelGap = 12;
            [Tooltip("Padding inside a panel")] [Range(0, 40)] public float inner = 14;
            [Tooltip("General gap")] [Range(0, 30)] public float gap = 8;
            [Tooltip("Top bar: distance from the top")] [Range(0, 30)] public float barY = 8;
            [Tooltip("Top bar and button height")] [TapSize] [Range(40, 100)] public float barHeight = 52;
            [Tooltip("Back button width")] [Range(60, 240)] public float menuButton = 100;
            [Tooltip("Deck picker width")] [Range(160, 600)] public float deckDropdown = 340;
            [Tooltip("Count chip width")] [Range(60, 240)] public float mainChip = 112;
            [Tooltip("Saved label width")] [Range(60, 240)] public float saved = 110;
            [Tooltip("Delete button width")] [Range(60, 240)] public float delete = 88;
            [Tooltip("Paste code button width")] [Range(60, 240)] public float paste = 124;
            [Tooltip("Copy code button width")] [Range(60, 240)] public float copy = 124;
            [Tooltip("Undo button width")] [Range(48, 200)] public float undo = 80;
            [Tooltip("Preview panel width")] [Range(200, 500)] public float detailsWidth = 308;
            [Tooltip("Preview panel: the most on a wide screen")] [Range(200, 600)] public float detailsMaxWidth = 360;
            [Tooltip("Card grids: the narrowest cell")] [Range(60, 200)] public float minCell = 100;
            [Tooltip("Card grids: the widest cell")] [Range(80, 300)] public float maxCell = 160;
            [Tooltip("Card grids: the most columns")] [Range(2, 12)] public int maxColumns = 8;
            [Tooltip("Filter bar: Sort button width")] [Range(60, 240)] public float sortWidth = 150;
            [Tooltip("Filter bar: Clear button width")] [Range(48, 200)] public float clearWidth = 96;
            [Tooltip("Filter bar: width of \"Showing n of m\"")] [Range(80, 300)] public float showingWidth = 190;
            [Tooltip("Filter bar: Level button width")] [Range(60, 200)] public float levelWidth = 108;
            [Tooltip("Filter bar: Attribute button width")] [Range(60, 240)] public float attributeWidth = 130;
            [Tooltip("Filter bar: Monster type button width")] [Range(60, 240)] public float typeWidth = 116;
            [Tooltip("Filter bar: ATK button width")] [Range(60, 200)] public float attackWidth = 108;
            [Tooltip("Level picker: one level button")] [TapSize] [Range(40, 100)] public float levelCell = 56;
            [Tooltip("Search field height")] [TapSize] [Range(40, 100)] public float searchHeight = 48;
            [Tooltip("Chip row height")] [TapSize] [Range(40, 100)] public float chipHeight = 48;
            [Tooltip("Chip widths: All, Monster, Spell, Trap, Extra")] public float[] chipWidths = { 52, 100, 80, 72, 80 };
            [Tooltip("Gap between chips")] [Range(0, 30)] public float chipGap = 6;
            [Tooltip("Card in its cell: width share")] [Range(0.5f, 1)] public float cardShare = 96f / 112f;
            [Tooltip("Cell: height of one line of the name (it has two)")] [Range(16, 48)] public float nameHeight = 24;
            [Tooltip("Cell: status line height")] [Range(14, 48)] public float statusHeight = 22;
            [Tooltip("Cell: the minus / plus button on the card")] [TapSize] [Range(40, 80)] public float cellAction = 48;
            [Tooltip("Deck grid: height of a group header (Monsters 24)")] [Range(24, 80)] public float groupHeader = 40;
            [Tooltip("Drop-down list: row height")] [TapSize] [Range(40, 100)] public float listRow = 48;
            [Tooltip("Drop-down list: text size")] [TextSize] [Range(16, 40)] public float listFont = 18;
            [Tooltip("Deck header: height (the count and its facts)")] [Range(70, 160)] public float headerHeight = 90;
            [Tooltip("Deck header: width of the big count")] [Range(80, 240)] public float bigCountWidth = 128;
            [Tooltip("Header line height (breakdown, extra, reason)")] [Range(20, 60)] public float headerLine = 28;
            [Tooltip("Preview: card width")] [Range(80, 300)] public float previewCard = 150;
            [Tooltip("Preview: card height as a multiple of its width")] [Range(1.2f, 1.8f)] public float previewAspect = 1.45f;
            [Tooltip("Preview: Remove / Add button height")] [TapSize] [Range(40, 100)] public float actionHeight = 52;
            [Tooltip("Notice band: the room it takes above the panels")] [Range(30, 100)] public float noticeHeight = 52;
            [Tooltip("Notice line and its close button: height")] [TapSize] [Range(30, 100)] public float noticeLine = 44;
            [Tooltip("Notice close button width")] [TapSize] [Range(30, 120)] public float noticeClose = 48;
        }

        [Serializable]
        public class ReplayGroup
        {
            [Tooltip("Margin at the screen edge")] [Range(0, 40)] public float margin = 12;
            [Tooltip("General gap")] [Range(0, 30)] public float gap = 8;
            [Tooltip("Padding inside a row")] [Range(0, 40)] public float inner = 14;
            [Tooltip("Top bar: distance from the top")] [Range(0, 30)] public float barY = 8;
            [Tooltip("Top bar and the buttons: height")] [TapSize] [Range(40, 100)] public float barHeight = 52;
            [Tooltip("Back button width")] [Range(60, 240)] public float backWidth = 100;
            [Tooltip("List row: height")] [Range(70, 200)] public float rowHeight = 92;
            [Tooltip("List row: width of Watch and Delete")] [Range(60, 200)] public float rowButton = 112;
        }

        // The seven steps all interface text snaps to (UiTheme.Snap). The smallest size any text may have stays 18 (UiTheme.MinTextSize).
        [Serializable]
        public class TextGroup
        {
            [Tooltip("Shown as 18 at the least (UiTheme.MinTextSize)")] [Range(12, 24)] public float caption = 16;
            [TextSize] [Range(12, 28)] public float label = 18;
            [TextSize] [Range(14, 36)] public float body = 22;
            [TextSize] [Range(18, 48)] public float heading = 30;
            [TextSize] [Range(24, 72)] public float title = 44;
            [TextSize] [Range(32, 100)] public float display = 64;
            [TextSize] [Range(48, 160)] public float hero = 96;
        }

        // What only a desktop (not Compact) has (Jad, 2026-11-17): the 720-unit canvas has no room for a square art box in the viewer, so a desktop lays out on
        // 1600 x 900 units (Compact keeps 1280 x 720). The left column and the life plates are wider and taller, and the card viewer takes its wide form.
        [Serializable]
        public class DesktopGroup
        {
            [Tooltip("Canvas reference width of a desktop (Compact stays 1280)")] [Range(1000, 2400)] public float referenceWidth = 1600;
            [Tooltip("Canvas reference height of a desktop (Compact stays 720)")] [Range(600, 1400)] public float referenceHeight = 900;
            [Tooltip("Width of the left column on a desktop (Compact: Left column > Width)")] [Range(200, 600)] public float leftColumnWidth = 316;
            [Tooltip("Height of a life-point plate on a desktop (Compact: Touch > Plate height)")] [Range(40, 160)] public float plateHeight = 84;
            [Tooltip("Wide card viewer: width of the square art box as a share of the panel")] [Range(0.3f, 1)] public float viewerArtShare = 1;
            [Tooltip("Wide card viewer: lines of description it must keep, else the viewer takes its small form")] [Range(1, 8)] public int viewerMinLines = 3;
        }

        [Serializable]
        public class TouchGroup
        {
            [Tooltip("The least a tap area may be: a pile chip and a Field slot are drawn smaller and padded up to it where there is room")] [TapSize] [Range(40, 96)] public float minTap = 48;
            [Tooltip("The gear takes a tap in a square of this size")] [TapSize] [Range(40, 120)] public float gearHit = 64;
            [Tooltip("Pile browser tabs and Close take a tap this tall")] [TapSize] [Range(40, 120)] public float tabHit = 64;
            [Tooltip("Prompt bar and zone bar buttons grow this much at top and bottom")] [Range(0, 30)] public float barTapPad = 8;
            [Tooltip("Card action menu: row height")] [TapSize] [Range(40, 120)] public float actionMenuRow = 64;
            [Tooltip("Drag threshold in millimetres")] [Range(0.5f, 6)] public float dragMillimetres = 2;
            [Tooltip("Long press on the prompt bar peeks: seconds")] [Range(0.2f, 1.5f)] public float longPressSeconds = 0.45f;
            // The left column of a phone is 720 units tall: the wide card viewer (the one a desktop has) needs the room these four take back.
            [Tooltip("Left column: height of a life-point plate (a desktop: Desktop > Plate height)")] [Range(40, 160)] public float plateHeight = 62;
            [Tooltip("Left column: height of the turn box, one line (a desktop: Left column > Turn box height)")] [Range(48, 200)] public float turnBoxHeight = 60;
            [Tooltip("Left column: size of the life point digits (a desktop: Left column > LP digit size)")] [TextSize] [Range(18, 80)] public float lpDigitSize = 28;
            [Tooltip("Left column: the gap above the opponent's plate, below yours and between the boxes (a desktop: Left column > Plate top, Plate bottom, Turn box gap, Viewer gap)")] [Range(0, 20)] public float columnGap = 6;
            [Tooltip("Card viewer: lines of description it must keep, else it takes its small form (a desktop: Desktop > Viewer min lines)")] [Range(1, 8)] public int viewerMinLines = 2;
        }
    }
}
