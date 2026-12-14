using DuelChaos.Engine;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The small pooled objects that PrimeTween drives. A tween's target is one of these, and its callback is a static method of the target, so
    // starting an effect allocates nothing. Each one checks that its scene object still exists: a screen that was built again may have taken it.
    public partial class FxView
    {
        // Something that plays now and is not a ghost (a flash, a number, a burst of pieces...): FinishAll ends it through its tween.
        internal abstract class FxItem
        {
            public Tween Handle;
        }

        // A ghost on a flight: from where it is to a place, along an arc, with size and angle following. It can turn over on the way, swell in the
        // middle and fade out in the second half.
        private sealed class GhostMover
        {
            public readonly CardView View;
            public readonly RectTransform Rt;
            public readonly CanvasGroup Group;
            public Tween Handle;
            private Vector2 from, to;
            private float fromScale, toScale, fromAngle, angleDelta, lift, bump, fadeTo;
            private Card peek;                 // turn to this card's face
            private CardBackDefinition toBack; // turn to this back
            private bool turned;
            private const float TurnFrom = 0.45f, TurnTo = 0.9f;   // the part of the flight in which the card turns

            public GhostMover(CardView view)
            {
                View = view;
                Rt = (RectTransform)view.transform;
                Group = view.GetComponent<CanvasGroup>();
            }

            public void Aim(Vector2 to, float toScale, float toAngle, float lift, Card peek, CardBackDefinition toBack, float bump, float fadeTo)
            {
                from = Rt.anchoredPosition;
                fromScale = Rt.localScale.x;
                fromAngle = Rt.localEulerAngles.z;
                this.to = to;
                this.toScale = toScale;
                angleDelta = Mathf.DeltaAngle(fromAngle, toAngle);
                this.lift = lift;
                this.peek = peek;
                this.toBack = toBack;
                this.bump = bump;
                this.fadeTo = fadeTo;
                turned = false;
            }

            public void Apply(float t)
            {
                if (Rt == null) return;
                Rt.anchoredPosition = FxMath.ArcPoint(from, to, lift, t);
                float scale = Mathf.LerpUnclamped(fromScale, toScale, t), width = 1;
                if (bump != 0) scale *= 1 + bump * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                if (peek != null || toBack != null)
                {
                    float u = Mathf.InverseLerp(TurnFrom, TurnTo, t);
                    width = FxMath.TurnWidth(u);
                    if (u >= 0.5f && !turned)
                    {
                        turned = true;
                        if (peek != null) View.Show(peek, true);
                        else
                        {
                            View.Show(View.Card, false);
                            View.SetBack(toBack);
                        }
                    }
                }
                Rt.localScale = new Vector3(scale * width, scale, 1);
                Rt.localRotation = Quaternion.Euler(0, 0, fromAngle + angleDelta * t);
                if (fadeTo < 1) View.SetAlpha(Mathf.Lerp(1f, fadeTo, Mathf.InverseLerp(0.5f, 1f, t)));
            }

            public void Stop()
            {
                if (Handle.isAlive) Handle.Stop();
            }
        }

        // A flash of light: a glow or a ring that grows and fades (or shrinks and fades, inward).
        internal sealed class FlashMover : FxItem
        {
            private readonly FxView owner;
            public readonly Image Image;
            private readonly RectTransform rt;
            private Color colour;
            private float from, to;

            public FlashMover(FxView owner, RectTransform parent)
            {
                this.owner = owner;
                Image = Ui.Image(parent, "Flash", Color.clear);
                Image.raycastTarget = false;
                rt = Image.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            }

            public void Begin(Sprite sprite, Vector2 at, Color colour, float size, bool inward)
            {
                this.colour = colour;
                from = inward ? size : size * 0.3f;
                to = inward ? size * 0.15f : size;
                Image.gameObject.SetActive(true);
                Image.transform.SetAsLastSibling();
                Image.sprite = sprite;
                Image.color = colour;
                rt.anchoredPosition = at;
                rt.sizeDelta = Vector2.one * from;
            }

            public void Apply(float t)
            {
                if (Image == null) return;
                rt.sizeDelta = Vector2.one * Mathf.Lerp(from, to, t);
                Image.color = new Color(colour.r, colour.g, colour.b, colour.a * (1 - t));
                if (t >= 1) owner.EndFlash(this);
            }
        }

        // A number or word that pops in, rises and fades.
        internal sealed class LabelMover : FxItem
        {
            private readonly FxView owner;
            public readonly TextMeshProUGUI Text;
            public readonly RectTransform Rect;
            private Vector2 at;
            private Color colour;
            private float distance, pop;

            public LabelMover(FxView owner, RectTransform parent)
            {
                this.owner = owner;
                Text = Ui.Text(parent, "FloatText", "", 54, Palette.Text, Ui.Theme.displayFont, TextAlignmentOptions.Center);
                Text.raycastTarget = false;
                Text.textWrappingMode = TextWrappingModes.NoWrap;
                Rect = Text.rectTransform;
                Rect.anchorMin = Rect.anchorMax = Rect.pivot = new Vector2(0.5f, 0.5f);
            }

            public void Begin(Vector2 at, Color colour, float distance, float pop)
            {
                this.at = at;
                this.colour = colour;
                this.distance = distance;
                this.pop = pop;
                Text.gameObject.SetActive(true);
                Text.transform.SetAsLastSibling();
                Rect.anchoredPosition = at;
                Rect.localScale = Vector3.one * 0.6f;
            }

            public void Apply(float t)
            {
                if (Text == null) return;
                Rect.anchoredPosition = at + Vector2.up * (distance * (1 - (1 - t) * (1 - t) * (1 - t)));
                float scale = t < 0.15f ? Mathf.Lerp(0.6f, pop, t / 0.15f) : Mathf.Lerp(pop, 1f, (t - 0.15f) / 0.3f);
                Rect.localScale = Vector3.one * scale;
                Text.color = new Color(colour.r, colour.g, colour.b, colour.a * (t < 0.6f ? 1 : 1 - (t - 0.6f) / 0.4f));
                if (t >= 1) owner.EndLabel(this);
            }
        }
    }
}
