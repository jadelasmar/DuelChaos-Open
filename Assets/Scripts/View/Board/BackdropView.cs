using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The board's backdrop: ONE object at the very back of the canvas, full bleed (also under a notch), made in code from
    // small sprites: the dark base, a warm ember glow low-left (your world) and a teal glow high-right (the foe's), a crack field, the wash of a
    // face-up Field Spell and a vignette. Nothing in it takes a click.
    //
    // The crack field, on a desktop only: three thin cracks spread over the canvas right of the side panel (the panel is opaque and holds the LP
    // plates, so a crack never lies behind their text). They show through the glass zones on purpose, at a peak alpha of 0.35. Each one draws in and
    // fades over several seconds, staggered, one PrimeTween tween per crack, looping. Off with "Reduce shake and flashes", at the Instant speed
    // (AmbientAllowed) and on a phone (none are made there): the backdrop is then the glows and the vignette only. Nothing here runs every frame.
    public class BackdropView
    {
        private const float GlowAlpha = 0.14f, VignetteAlpha = 0.85f, FieldAlpha = 0.18f, CrackAlpha = 0.35f;
        private const float FieldFadeSeconds = 0.8f, CrackSeconds = 9f, CrackStagger = 3.5f, CrackRest = 2f;
        private const float DrawShare = 0.55f;    // the first part of a crack's cycle draws it in, the rest fades it out
        private const float TipAlpha = 0.7f, TipSize = 22;   // the glowing point at the leading edge of a draw-in
        private const float MinCrackWidth = 300, CrackWidthShare = 0.36f, CrackMaxHeightShare = 0.3f;

        public readonly RectTransform Root;
        private readonly Crack[] cracks;
        private readonly Tween[] crackTweens;
        private readonly Image fieldWash;
        private Tween fieldFade;
        private Color fieldColour = Color.clear;

        public static bool AmbientAllowed(bool compact, bool reduceFx, float motionScale) => !compact && !reduceFx && motionScale > 0;

        // Ends every tween of the backdrop. The ambient cracks loop for ever on a Custom tween whose payload is not a Unity object, so PrimeTween cannot
        // tell that their images are gone: BackdropLife calls this when the backdrop's objects are destroyed (a rebuilt screen, a reloaded scene).
        public void Stop()
        {
            foreach (var tween in crackTweens) if (tween.isAlive) tween.Stop();
            if (fieldFade.isAlive) fieldFade.Stop();
        }

        // Rides on the backdrop's root: its OnDestroy is the one place that sees every way the backdrop can go.
        [ExecuteAlways]
        private sealed class BackdropLife : MonoBehaviour
        {
            public BackdropView View;
            private void OnDestroy() => View?.Stop();
        }

        public int CrackCount => cracks.Length;
        public bool AmbientRunning => AmbientTweens > 0;

        public int AmbientTweens
        {
            get
            {
                int alive = 0;
                foreach (var tween in crackTweens) if (tween.isAlive) alive++;
                return alive;
            }
        }

        // crackLeft: where the cracks may start, counted from the left edge of the canvas: the right edge of the side panel (safe-area inset plus panel).
        public BackdropView(RectTransform parent, bool compact, float crackLeft)
        {
            var theme = Ui.Theme;
            Root = Ui.Rect(parent, "Backdrop").Fill();
            Root.SetAsFirstSibling();
            Root.gameObject.AddComponent<BackdropLife>().View = this;

            Part("Base", Palette.Bg, null).rectTransform.Fill();
            Glow("EmberGlow", theme.you, new Vector2(0.12f, 0.18f), compact);
            Glow("TealGlow", theme.foe, new Vector2(0.88f, 0.82f), compact);

            var area = Rect.MinMaxRect(crackLeft, 0, parent.rect.width, parent.rect.height);
            int count = compact || area.width < MinCrackWidth ? 0 : UiSprites.CrackShapes;
            cracks = new Crack[count];
            crackTweens = new Tween[count];
            for (int i = 0; i < count; i++) cracks[i] = MakeCrack(i, area);

            fieldWash = Part("FieldTint", Color.clear, null);
            fieldWash.rectTransform.Fill();

            Part("Vignette", new Color(theme.scrim.r, theme.scrim.g, theme.scrim.b, VignetteAlpha), UiSprites.Vignette()).rectTransform.Fill();
        }

        private Image Part(string name, Color colour, Sprite sprite)
        {
            var image = Ui.Image(Root, name, colour, sprite);
            image.raycastTarget = false;
            return image;
        }

        private void Glow(string name, Color colour, Vector2 anchor, bool compact)
        {
            var glow = Part(name, new Color(colour.r, colour.g, colour.b, GlowAlpha), FxSprites.Glow).rectTransform;
            glow.anchorMin = glow.anchorMax = anchor;
            glow.sizeDelta = compact ? new Vector2(900, 620) : new Vector2(870, 600);
        }

        // Where the centre of each crack lies in the area, as fractions of it: one high on the left, one in the middle right, one low. Odd ones draw in
        // from the right. Hidden until the ambient starts.
        private static readonly Vector2[] CrackSpots = { new Vector2(0.28f, 0.8f), new Vector2(0.74f, 0.5f), new Vector2(0.4f, 0.2f) };

        private Crack MakeCrack(int i, Rect area)
        {
            var crack = Part("Crack" + i, Color.white, UiSprites.Crack(i));
            crack.type = Image.Type.Filled;
            crack.fillMethod = Image.FillMethod.Horizontal;
            crack.fillOrigin = i % 2 == 0 ? (int)Image.OriginHorizontal.Left : (int)Image.OriginHorizontal.Right;
            float aspect = crack.sprite.rect.height / crack.sprite.rect.width;
            float width = Mathf.Min(area.width * CrackWidthShare, area.height * CrackMaxHeightShare / aspect), height = width * aspect;
            var centre = new Vector2(Mathf.Clamp(area.x + CrackSpots[i].x * area.width, area.xMin + width / 2, area.xMax - width / 2),
                                     Mathf.Clamp(area.y + CrackSpots[i].y * area.height, area.yMin + height / 2, area.yMax - height / 2));
            var rect = crack.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = centre;
            rect.sizeDelta = new Vector2(width, height);
            var tip = Ui.Image(rect, "Tip" + i, Color.clear, FxSprites.Glow);
            tip.raycastTarget = false;
            tip.rectTransform.sizeDelta = Vector2.one * TipSize;
            var drawer = new Crack(crack, tip, UiSprites.CrackSpine(i), UiSprites.Crack(i).rect.height);
            drawer.Draw(1);
            crack.gameObject.SetActive(false);
            return drawer;
        }

        // One crack: the cracked line (a filled Image) and the glowing tip that rides its leading edge, so the cut of the fill is never seen as a hard
        // vertical edge: the tip is a point of rift light on the line where the fill ends.
        private sealed class Crack
        {
            public readonly Image Line;
            private readonly Image tip;
            private readonly float[] spine;
            private readonly float height;
            private readonly bool fromLeft;

            public Crack(Image line, Image tip, float[] spine, float height)
            {
                Line = line;
                this.tip = tip;
                this.spine = spine;
                this.height = height;
                fromLeft = line.fillOrigin == (int)Image.OriginHorizontal.Left;
            }

            // t = 0 at the start of a cycle, 1 at its end: drawn in over the first DrawShare of it, then faded out. At 0 and at 1 nothing shows.
            public void Draw(float t)
            {
                float draw = Mathf.Clamp01(t / DrawShare);
                float fade = t < DrawShare ? 1 : 1 - (t - DrawShare) / (1 - DrawShare);
                float fill = 1 - (1 - draw) * (1 - draw);
                Line.fillAmount = fill;
                Line.color = new Color(1, 1, 1, CrackAlpha * fade * Mathf.Min(1, draw * 4));

                float x = fromLeft ? fill : 1 - fill;
                float y = spine[Mathf.Clamp(Mathf.RoundToInt(x * (spine.Length - 1)), 0, spine.Length - 1)] / height;
                tip.rectTransform.anchorMin = tip.rectTransform.anchorMax = new Vector2(x, y);
                tip.color = new Color(Palette.Rift.r, Palette.Rift.g, Palette.Rift.b, TipAlpha * Mathf.Sin(Mathf.PI * draw));
            }
        }

        public void DrawCrack(int index, float t) => cracks[index].Draw(t);

        public void SetAmbient(bool on)
        {
            on &= cracks.Length > 0;
            if (on == AmbientRunning) return;
            for (int i = 0; i < cracks.Length; i++)
            {
                if (on)
                {
                    cracks[i].Line.gameObject.SetActive(true);
                    crackTweens[i] = Tween.Custom(cracks[i], 0f, 1f, CrackSeconds, static (crack, t) => crack.Draw(t), Ease.Linear, -1, CycleMode.Restart,
                                                  startDelay: i * CrackStagger, endDelay: CrackRest, useUnscaledTime: true);
                    continue;
                }
                crackTweens[i].Stop();
                cracks[i].Draw(1);
                cracks[i].Line.gameObject.SetActive(false);
            }
        }

        // A face-up Field Spell (Crimson Wisp...) washes the backdrop in its colour; Color.clear = none. It fades (0.8 s), at once at the Instant speed.
        public void SetFieldTint(Color colour)
        {
            if (colour == fieldColour) return;
            fieldColour = colour;
            var target = colour.a > 0 ? new Color(colour.r, colour.g, colour.b, FieldAlpha) : new Color(fieldWash.color.r, fieldWash.color.g, fieldWash.color.b, 0);
            if (fieldFade.isAlive) fieldFade.Stop();
            if (CardFeel.MotionScale <= 0) { fieldWash.color = target; return; }
            fieldFade = Tween.Color(fieldWash, target, FieldFadeSeconds * CardFeel.MotionScale, Ease.InOutSine, useUnscaledTime: true);
        }
    }
}
