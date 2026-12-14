using UnityEngine;

namespace DuelChaos.View
{
    // The "Two Worlds" palette (Jad, 2026-10-28). UiTheme takes its colour tokens from here, and the effects use it directly.
    // You is your world and good news, Foe is the opponent's world, Rift is the light between them and the only critical colour (a big hit, low life
    // points, the attacker). Danger is none of the two worlds: it marks what went wrong or what hurts. Bg, Well, Panel, Raised, Hover and Line are the dark
    // neutral surfaces, from the back of the screen to the lines between things (the collector's binder shift, Jad 2026-11-22).
    public static class Palette
    {
        public static readonly Color Bg = UiTheme.Hex("#07080D");
        public static readonly Color Well = UiTheme.Hex("#0B0D14");     // elevation 0: a recess (a card slot, a field) sunk into a panel
        public static readonly Color Panel = UiTheme.Hex("#121520");
        public static readonly Color Raised = UiTheme.Hex("#1A1E2B");   // lighter than a panel, darker than a line
        public static readonly Color Hover = UiTheme.Hex("#232838");    // a raised surface under the pointer
        public static readonly Color Line = UiTheme.Hex("#2A3042");
        public static readonly Color You = UiTheme.Hex("#FF7A2F");
        public static readonly Color Foe = UiTheme.Hex("#2FD6C4");
        public static readonly Color Danger = UiTheme.Hex("#FF4D6A");   // errors, refusals, LP loss: separate from the team colours
        public static readonly Color Edge = UiTheme.Hex("#05050A");     // the solid lower edge of a button or panel: its depth, drawn once
        public static readonly Color Rift = UiTheme.Hex("#FFF0C4");
        public static readonly Color Text = UiTheme.Hex("#EFEAF5");
        public static readonly Color Rim = new Color(Text.r, Text.g, Text.b, 0.08f);   // the 1 px light line along the top of a raised surface (declared after Text: static fields start in order)
        public static readonly Color Shadow = new Color(0, 0, 0, 0.55f);               // tint of the soft drop-shadow sprite
        public static readonly Color Sheen = Color.white;                              // tint of the foil band (its own alpha is in the sprite)
        public static readonly Color Muted = UiTheme.Hex("#9A97B2");    // secondary text, disabled text, quiet borders
    }
}
