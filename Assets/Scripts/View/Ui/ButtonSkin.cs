using UnityEngine;

namespace DuelChaos.View
{
    public enum ButtonState { Normal, Hover, Pressed, Disabled }

    // How a button looks: the fill, the edge and the label, how much it glows (0 = not at all) and how big it is (a press squashes it a little).
    public struct ButtonLook
    {
        public Color Fill, Edge, Label;
        public float Glow, Scale;
    }

    // The look of every button style in every state, as data and with no scene object, so it can be tested.
    //   Primary: a you-colour block. Hover brightens it and lights its edge; a press darkens it.
    //   Secondary: an outline on glass in your colour. Hover fills it with the colour and glows; a press fills it stronger.
    //   Danger: a ghost in the danger colour (its label); hover adds a danger tint, the edge and the glow, a press tints it stronger.
    //   Neutral: a quiet raised fill with a line and text colour (and a rim); hover lifts the fill to `hover` and the line, no glow.
    //   Ghost: no box (a see-through fill and edge) until hover or press; GhostOff is the same with dim text and no hover.
    //   Flat: a menu row, nothing drawn until the pointer is over it.
    //   Disabled: raised grey with dim text. A greyed-out button still clicks, so it can say why not.
    // A phone has no hover, so there the glow layer is never used.
    public static class ButtonSkin
    {
        public const float PressScale = 0.96f;
        private const float HoverGlow = 0.55f;

        public static ButtonLook Resolve(ButtonStyle style, ButtonState state, UiTheme theme, bool compact)
        {
            var glass = theme.GlassFill(compact);
            float glow = compact ? 0 : HoverGlow;
            if (style == ButtonStyle.GhostOff)   // a ghost that cannot be used now: still no box, only dim text
                return new ButtonLook { Fill = Clear(theme.hover), Edge = Clear(theme.line), Label = theme.muted, Glow = 0, Scale = 1 };
            if (style == ButtonStyle.Disabled || state == ButtonState.Disabled)
                return new ButtonLook { Fill = theme.raised, Edge = theme.line, Label = theme.muted, Glow = 0, Scale = 1 };
            float scale = state == ButtonState.Pressed ? PressScale : 1;
            bool hover = state == ButtonState.Hover, pressed = state == ButtonState.Pressed;
            switch (style)
            {
                case ButtonStyle.Primary:
                {
                    var fill = pressed ? Color.Lerp(theme.focus, theme.bg, 0.25f) : hover ? Color.Lerp(theme.focus, Color.white, 0.25f) : theme.focus;
                    return new ButtonLook { Fill = fill, Edge = hover ? Color.white : theme.focus, Label = theme.bg, Glow = hover ? glow : 0, Scale = scale };
                }
                case ButtonStyle.Flat:
                    return new ButtonLook
                    {
                        Fill = pressed ? theme.line : hover ? theme.raised : Clear(theme.raised), Edge = hover || pressed ? theme.line : Clear(theme.line),
                        Label = theme.text, Glow = 0, Scale = scale
                    };
                case ButtonStyle.Neutral:   // a quiet raised fill with a line (and the rim ButtonFx draws): orange is kept for the selection, the primary action and the focus ring
                    return new ButtonLook
                    {
                        Fill = pressed ? theme.line : hover ? theme.hover : theme.raised,
                        Edge = hover || pressed ? theme.muted : theme.line, Label = theme.text, Glow = 0, Scale = scale
                    };
                case ButtonStyle.Ghost:   // no box until the pointer is over it or it is pressed
                    return new ButtonLook
                    {
                        Fill = pressed ? theme.line : hover ? theme.hover : Clear(theme.hover), Edge = hover || pressed ? theme.line : Clear(theme.line),
                        Label = theme.text, Glow = 0, Scale = scale
                    };
                case ButtonStyle.ChipOn:   // a switched-on filter chip: your colour at 18 % (a little more under the pointer), your edge, your label
                {
                    var tint = theme.focus;
                    tint.a = pressed ? 0.34f : hover ? 0.26f : 0.18f;
                    return new ButtonLook { Fill = tint, Edge = theme.focus, Label = theme.focus, Glow = 0, Scale = scale };
                }
                case ButtonStyle.Danger:   // a ghost in the danger colour: its box (a danger tint and edge) comes with the pointer
                {
                    var tint = theme.danger;
                    tint.a = pressed ? 0.3f : hover ? 0.18f : 0;
                    return new ButtonLook { Fill = tint, Edge = hover || pressed ? theme.danger : Clear(theme.danger), Label = theme.danger, Glow = hover ? glow : 0, Scale = scale };
                }
                default:   // Secondary: an outline in your colour on glass
                {
                    var fill = pressed ? Over(glass, theme.focus, 0.32f, 1f) : hover ? Over(glass, theme.focus, 0.2f, 0.95f) : glass;
                    return new ButtonLook { Fill = fill, Edge = theme.focus, Label = hover || pressed ? theme.text : theme.focus, Glow = hover ? glow : 0, Scale = scale };
                }
            }
        }

        private static Color Clear(Color colour) => new Color(colour.r, colour.g, colour.b, 0);

        // The glass with the accent mixed in, at the given alpha.
        private static Color Over(Color glass, Color accent, float mix, float alpha)
        {
            var colour = Color.Lerp(glass, accent, mix);
            colour.a = alpha;
            return colour;
        }
    }
}
