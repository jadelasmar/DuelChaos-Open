using TMPro;
using UnityEngine;

namespace DuelChaos.View
{
    // The values of the board's look: the zones are glass with a thin edge in their team's colour (UiTheme.you / foe), the
    // player on turn has a glowing border. The Board Style panel in the DEBUG menu changes these live.
    [System.Serializable]
    public class BoardStyle
    {
        public float edgeAlpha = 0.32f;          // a zone's edge at rest (it lights up under the pointer, while it holds a card, where a card could go)
        public float outlineWidth = 1.5f;        // px
        public float glassFill = 0.35f;          // alpha of the glass of a zone (monster row, piles)
        public float glassFillDark = 0.55f;      // alpha of the glass of a Spell & Trap zone: a little more solid, so the two rows read apart
        public float labelAlpha = 0.45f;         // "DECK", "GRAVE", "FIELD"...
        public float tilt = 20;                  // degrees the board is tilted back (0 = flat); needs the perspective camera
        public float activeAlpha = 0.9f;         // alpha of the glowing border round the player on turn
        public float activeFade = 0.4f;          // seconds to fade that glow in and out

        public void CopyFrom(BoardStyle other) => JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(other), this);
    }

    // The one place for colours, fonts and sprites. Views never hard-code a colour.
    // The asset lives at Assets/Settings/UiTheme.asset and is filled by DuelChaos > Build Duel UI.
    [CreateAssetMenu(menuName = "DuelChaos/UI Theme")]
    public class UiTheme : ScriptableObject
    {
        // Palette "Two Worlds" (Jad, 2026-10-28): a dark base, panels, ONE colour for your world (you: "you can act",
        // buttons), ONE for the foe's world (foe: the opponent, danger), and the rift light only for the critical moment. Everything else is neutral;
        // the cards bring their own colours. Build Duel UI copies these values into the theme asset (DuelUiBuilder.ApplyPalette), so a change here needs one rebuild.
        [Header("Colour tokens")]
        public Color bg = Palette.Bg;
        public Color panel = Palette.Panel;         // the surface of a panel (drawn a little see-through: GlassFill)
        public Color well = Palette.Well;           // elevation 0: a recess sunk into a panel
        public Color raised = Palette.Raised;
        public Color hover = Palette.Hover;         // a raised surface under the pointer
        public Color rim = Palette.Rim;             // the 1 px light line along the top edge of a raised surface (text at 8%)
        public Color shadow = Palette.Shadow;       // tint of the soft drop-shadow sprite
        public Color sheen = Palette.Sheen;         // tint of the foil band that crosses a card once
        public Color edge = Palette.Edge;           // the solid lower edge of a menu entry or panel (4-6 px): static depth
        public Color line = Palette.Line;           // the thin lines between things; the edge of a solid panel
        public Color text = Palette.Text;
        public Color muted = Palette.Muted;         // secondary and disabled text, quiet borders
        public Color focus = Palette.You;           // "you can act" glow, primary button, turn banner on your turn
        public Color you = Palette.You;
        public Color foe = Palette.Foe;             // the opponent
        public Color danger = Palette.Danger;       // an error, the "can't do that" toast, the surrender dialog, LP-loss text, the declared-name tag: separate from the team colours (the rift light stays for the critical moment and the attacker)
        public Color critical = Palette.Rift;       // the critical moment: LP under 1,000, a heavy loss of life points, banners; also the attacker halo
        public Color working = Color.Lerp(Palette.You, Palette.Text, 0.5f);   // a lasting effect that is running (pulse, countdown ring): a pale you, a soft pulse (not a frame)
        public Color attack = Palette.Foe;          // a monster your attacker can hit
        public Color attacker = Palette.Rift;       // your monster choosing what to attack: the rift light, so it differs from your highlights and the foe's brackets
        // Attack targets, by what the battle would do (BattleForecast).
        public Color battleWin = Palette.You;       // it is destroyed, your monster survives
        public Color battleDraw = Palette.Muted;    // both destroyed, or nothing happens: neutral
        public Color battleLose = Palette.Foe;      // your monster dies, or you take damage
        public Color battleUnknown = Palette.Text;  // face-down, its DEF is hidden
        // Effect beams (CardAffectedMessage): what a card's effect did to another card.
        public Color affectStop = Palette.Foe;      // stopped / negated
        public Color affectUp = Palette.You;        // ATK up
        public Color affectDown = Palette.Muted;    // ATK down
        public Color affectMove = Palette.Text;     // redirected / position forced
        public Color statUp = Palette.You;          // an ATK / DEF higher than the printed one
        public Color statDown = Palette.Foe;        // lower than the printed one
        public Color monsterColour = Palette.You;       // zone group colours: the chip on top of the card viewer
        public Color spellTrapColour = Palette.Foe;     // (grave = muted, deck = you)
        public Color fieldColour = Palette.Muted;       // field and fusion
        // Fills that are only used in one place, kept here so no view hard-codes a colour.
        public Color bannerFill = Color.Lerp(Palette.Bg, Palette.You, 0.18f);   // the turn banner: the bg pulled towards your world
        public Color toastFill = Color.Lerp(Palette.Bg, Palette.Danger, 0.18f);  // the "can't do that" toast: the bg pulled towards the danger colour
        public Color scrim = Color.Lerp(Palette.Bg, Color.black, 0.5f);         // what dims the board behind a question or a menu (Scrim(alpha))

        // Type scale (Phase 2a): seven sizes for all interface text, instead of the 25 that grew by hand. Caption 16, Label 18, Body 22, Heading 30,
        // Title 44, Display 64, Hero 96 (the life points, a heavy hit). Text of a card is part of its picture and is not on this scale.
        // The smallest size is 18 on every platform (one layout, 1280 x 720 units, Jad 2026-11-16): on a phone the whole 1080 px high screen is only about 6.5 cm,
        // so 18 units (about 1.7 mm) is the least that can be read held at arm's length, and the same units on a monitor are 27 px.
        // The values come from LayoutTuning.text; the array is rebuilt only when the tuning object or its Version changes (a test's Override has no Version bump).
        private static float[] typeSteps;
        private static LayoutTuning typeStepsFrom;
        private static int typeStepsVersion = -1;

        public static float[] TypeSteps
        {
            get
            {
                var t = LayoutTuning.Current;
                if (typeSteps == null || typeStepsFrom != t || typeStepsVersion != LayoutTuning.Version)
                {
                    var s = t.text;
                    typeSteps = new[] { s.caption, s.label, s.body, s.heading, s.title, s.display, s.hero };
                    typeStepsFrom = t; typeStepsVersion = LayoutTuning.Version;
                }
                return typeSteps;
            }
        }
        public const float MinTextSize = 18;

        // The DUEL CHAOS wordmark of the main menu is the one documented exception to this scale (96, the Hero step). It is the first thing a player sees and
        // the only text that is a logo, not interface text. StartScreenLayout steps it down the scale when the column is too narrow.
        public const float Wordmark = 96;

        // The size on the scale that a wanted size falls to (the middle of two steps goes to the smaller one), never under the minimum.
        public static float Snap(float size)
        {
            var steps = TypeSteps;   // the buckets stay fixed; only the size each one returns is tuned
            float step = size <= 16 ? steps[0] : size <= 20 ? steps[1] : size <= 24 ? steps[2] : size <= 36 ? steps[3] : size <= 52 ? steps[4] : size <= 78 ? steps[5] : steps[6];
            return Mathf.Max(step, MinTextSize);
        }

        // Corner radius tokens (pixels of the reference screen). (The spacing tokens were never read: spacing is set where it is used.)
        // Collector's binder (Jad, 2026-11-22): panels 10, buttons 8, chips and badges a full pill (the radius is the biggest a chip is high / 2; Pill(height) is exact).
        public const float RadiusPanel = 10, RadiusButton = 8, RadiusChip = 14;

        // The chamfer (the top-left and bottom-right corner cut at 45 degrees): since the binder restyle only the logo and the banners keep it; ChamferCard is the
        // cut a main-menu entry used to have (StartScreenLayout.Cut still sizes it; Ui.Card now uses it as a corner radius).
        public const float ChamferPanel = 10, ChamferCard = 16;

        // The size of the heading of a section or a card in a menu (Settings sections, the Host and Join cards).
        public const float Section = 22;

        // The glass of a panel: a little see-through on a desktop; nearly solid on a phone (light layers, measured later).
        public Color GlassFill(bool compact) => new Color(panel.r, panel.g, panel.b, compact ? 0.96f : 0.82f);

        public Color Scrim(float alpha) => new Color(scrim.r, scrim.g, scrim.b, alpha);

        // How the board looks (Jad, 2026-10-22). The Board Style panel in the DEBUG menu changes these live;
        // "Set as default" writes them into the theme asset (in the Editor).
        [Header("Board style")]
        public BoardStyle board = new BoardStyle();

        [Header("Fonts (TMP font assets)")]
        // Font roles (Jad, 2026-11-22): Big Shoulders only for numerals (LP, counts) and the wordmark; headings and buttons are Barlow. Big Shoulders is condensed:
        // its strokes close up below MinBigShouldersSize, so Ui.Text swaps smaller text to Barlow Bold.
        public TMP_FontAsset displayFont;    // Big Shoulders ExtraBold: numerals, the wordmark, banners
        public TMP_FontAsset headingFont;    // Barlow Bold: buttons, headings, phase abbreviations (Build Fonts assigns it; an older asset still holds Big Shoulders Bold until then)
        public TMP_FontAsset bodyFont;       // Barlow Medium
        public TMP_FontAsset labelFont;      // Barlow SemiBold
        public TMP_FontAsset bodyRegular;    // Barlow Regular
        public TMP_FontAsset bodyBold;       // Barlow Bold: small captions and card text

        public const float MinBigShouldersSize = 22;
        // The condensed heading font closes up below MinBigShouldersSize: a smaller heading uses Barlow Bold.
        public TMP_FontAsset HeadingFor(float size) => size >= MinBigShouldersSize ? headingFont : bodyBold;

        // By the asset, not the slot: headingFont is Barlow Bold now (the same asset as bodyBold), unless an older theme still holds Big Shoulders Bold.
        public bool IsBigShoulders(TMP_FontAsset font) => font != null && (font == displayFont || font == headingFont && font != bodyBold && font.name.StartsWith("BigShoulders", System.StringComparison.Ordinal));

        [Header("Card art (index = CardFrame enum)")]
        public TextAsset layoutJson;         // Assets/Art/UI/ui-layout.json
        public Sprite[] frames = new Sprite[7];
        public Sprite[] brackets = new Sprite[7];
        public Sprite[] levelPips = new Sprite[7];   // one picture (coloured, drawn untinted) for every type; a spell or trap never shows it

        [Header("Icons, backs, slots")]
        public Sprite iconQuick;
        public Sprite iconCounter;
        public Sprite iconPlus, iconSearch, iconClose, iconMinus, iconCheck, iconChevron, iconDot;   // white line icons (a button or a chip tints them): Assets/Art/UI/Icons
        public Sprite iconUndo, iconCopy, iconPaste, iconTrash, iconSort, iconFilter, iconBack;      // Lucide (Credits.md); null until Build Duel UI has found them
        public Sprite cardBack;              // the whole default back (Steel Rings), for places without an effect
        public CardBackDefinition[] cardBacks = new CardBackDefinition[0];   // the seven backs; [0] is the default
        public CardBackDefinition defaultBack;

        // The back a team uses. (Chosen per deck once the deck builder exists, milestone 6; until then team 1 and 2 differ.)
        public CardBackDefinition BackFor(int teamIndex) =>
            cardBacks != null && cardBacks.Length > 0 ? cardBacks[teamIndex % cardBacks.Length] : defaultBack;
        public Sprite slotSelectable;

        [Header("Board: the tile an empty zone shows")]
        public Sprite zoneMonster, zoneSpellTrap, zoneField, zoneGrave, zoneDeck, zoneFusion, zoneBanished;

        // [NonSerialized]: otherwise a domain reload would keep an empty CardLayout here instead of re-parsing the JSON.
        [System.NonSerialized] private CardLayout layout;
        public CardLayout Layout => layout ?? (layout = CardLayout.Parse(layoutJson.text));

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var colour);
            return colour;
        }
    }
}
