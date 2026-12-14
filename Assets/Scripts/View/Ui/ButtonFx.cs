using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The states of a button (normal, hover, pressed, disabled): it fades to the look of ButtonSkin in 0.12 s, glows on hover, and squashes a little
    // when it is pressed. Instant (CardFeel.MotionScale 0) changes the look at once. It only listens to the pointer; the click itself is the uGUI Button's
    // and the sound is Clickable's, so nothing of that changes.
    public class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private const float FadeSeconds = 0.12f, SquashSeconds = 0.07f;

        private Image edge, fill, glow, rim, icon;
        private TextMeshProUGUI label;
        private ButtonStyle style;
        private ButtonLook shown, from, to;
        private Tween fade, squash;
        private bool pointerInside, pointerDown;

        public ButtonState State { get; private set; }

        // The three parts of the button (its edge Image, the Fill inside it and the label), and the style it starts in.
        public ButtonFx Init(Image edge, Image fill, TextMeshProUGUI label, ButtonStyle style)
        {
            this.edge = edge;
            this.fill = fill;
            this.label = label;
            var rimTransform = fill.transform.Find("DecorRim");   // the rim fades with the fill: a ghost has no box, so no light line either
            rim = rimTransform != null ? rimTransform.GetComponent<Image>() : null;
            SetStyle(style);
            return this;
        }

        // A picture next to the label (a ghost icon button) that wears the label's colour in every state.
        public void SetIcon(Image picture)
        {
            icon = picture;
            icon.color = shown.Label;
        }

        private static bool Off(ButtonStyle style) => style == ButtonStyle.Disabled || style == ButtonStyle.GhostOff;

        // A new style: the look of its normal state (a greyed-out style is its disabled look), shown at once.
        public void SetStyle(ButtonStyle style)
        {
            this.style = style;
            Show(Look(Off(style) ? ButtonState.Disabled : ButtonState.Normal), instant: true);
            State = Off(style) ? ButtonState.Disabled : ButtonState.Normal;
        }

        public void SetState(ButtonState state)
        {
            if (Off(style)) state = ButtonState.Disabled;
            State = state;
            Show(Look(state), instant: CardFeel.MotionScale <= 0);
        }

        private ButtonLook Look(ButtonState state) => ButtonSkin.Resolve(style, state, Ui.Theme, HudView.Compact);

        private void Show(ButtonLook look, bool instant)
        {
            if (fade.isAlive) fade.Stop();
            if (squash.isAlive) squash.Stop();
            to = look;
            if (instant)
            {
                Apply(look);
                transform.localScale = Vector3.one * look.Scale;
                return;
            }
            from = shown;
            fade = Tween.Custom(this, 0f, 1f, FadeSeconds * CardFeel.MotionScale, static (b, t) => b.Blend(t), Ease.OutQuad, useUnscaledTime: true);
            float scale = transform.localScale.x;
            squash = Tween.Scale(transform, scale, look.Scale, SquashSeconds * CardFeel.MotionScale, look.Scale < scale ? Ease.OutQuad : Ease.OutBack, useUnscaledTime: true);
        }

        private void Blend(float t)
        {
            Apply(new ButtonLook
            {
                Fill = Color.Lerp(from.Fill, to.Fill, t), Edge = Color.Lerp(from.Edge, to.Edge, t), Label = Color.Lerp(from.Label, to.Label, t),
                Glow = Mathf.Lerp(from.Glow, to.Glow, t), Scale = to.Scale
            });
        }

        private void Apply(ButtonLook look)
        {
            shown = look;
            edge.color = look.Edge;
            fill.color = look.Fill;
            label.color = look.Label;
            if (icon != null) icon.color = look.Label;
            if (rim != null) rim.color = Ui.WithAlpha(Ui.Theme.rim, Ui.Theme.rim.a * look.Fill.a);
            if (look.Glow > 0 && glow == null) MakeGlow();
            if (glow != null)
            {
                glow.gameObject.SetActive(look.Glow > 0);
                glow.color = new Color(look.Edge.r, look.Edge.g, look.Edge.b, look.Glow);
            }
        }

        // A soft halo just outside the edge (a thin line and a glow outwards, with the button's round corners), made the first time it is needed.
        private void MakeGlow()
        {
            glow = Ui.Image(transform, "Glow", Color.clear, UiSprites.RoundGlow(UiTheme.RadiusButton));
            glow.type = Image.Type.Sliced;
            glow.raycastTarget = false;
            glow.rectTransform.Fill(-UiSprites.GlowMargin);
        }

        public void OnPointerEnter(PointerEventData eventData) { pointerInside = true; Refresh(); }
        public void OnPointerExit(PointerEventData eventData) { pointerInside = false; Refresh(); }
        public void OnPointerDown(PointerEventData eventData) { pointerDown = true; Refresh(); }
        public void OnPointerUp(PointerEventData eventData) { pointerDown = false; Refresh(); }

        private void Refresh() => SetState(pointerDown ? ButtonState.Pressed : pointerInside ? ButtonState.Hover : ButtonState.Normal);

        // A hidden menu must not come back with a button that is still lit.
        private void OnDisable()
        {
            if (edge == null) return;
            pointerInside = pointerDown = false;
            if (fade.isAlive) fade.Stop();
            if (squash.isAlive) squash.Stop();
            State = Off(style) ? ButtonState.Disabled : ButtonState.Normal;
            Apply(Look(State));
            transform.localScale = Vector3.one;
        }
    }
}
