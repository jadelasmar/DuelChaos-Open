using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The two short effects of the card on show in the deck builder's details: a pick pops the card (1 to 1.03 and back) while its glow fades in (0.12 s), then a foil
    // band crosses it once (0.6 s). One instance, one band and one RectMask2D for the whole screen, reused for every card; the mask object is off again after the pass,
    // so nothing runs or draws while idle. No band at the Instant speed or with "Reduce shake and flashes"; the pop and the fade need no flashing, but they follow the
    // same switch so that a reduced-motion player sees a still card. The card ends the pop at scale 1: its rect, and so the layout, never changes.
    public sealed class CardShine
    {
        public const float PopScale = 1.03f, PopSeconds = 0.12f, SheenSeconds = 0.6f, SheenTilt = 20, BandShare = 0.45f;

        private readonly RectTransform card, mask, band;
        private readonly Image glow;
        private readonly bool popsCard;
        private float travel;
        private float glowAlpha;
        private Tween pop, fade, sweep;

        // card: the face of the card (the band is clipped to its rect); glow: the Image behind it that fades in. popsCard false: the card keeps its size (the card
        // viewer's picture box is placed again for every card, about its corner).
        public CardShine(RectTransform card, Image glow, bool popsCard = true)
        {
            this.card = card; this.glow = glow; this.popsCard = popsCard;
            mask = Ui.Rect(card, "DecorSheenMask");
            mask.Fill();
            mask.gameObject.AddComponent<RectMask2D>();
            var image = Ui.Image(mask, "DecorSheen", Ui.Theme.sheen, UiSprites.Sheen());
            image.raycastTarget = false;
            band = image.rectTransform;
            band.anchorMin = band.anchorMax = band.pivot = new Vector2(0.5f, 0.5f);
            band.localRotation = Quaternion.Euler(0, 0, -SheenTilt);
            mask.gameObject.SetActive(false);
        }

        // The band is sized to the card's rect as it is when it plays (a viewer places its picture box again for every card).
        private void Measure()
        {
            var size = card.rect.size;
            band.sizeDelta = new Vector2(size.x * BandShare, size.y * 1.8f);   // tall enough to still cover the corners once it is turned
            travel = (size.x + size.x * BandShare) / 2 + size.y * Mathf.Tan(SheenTilt * Mathf.Deg2Rad) * 0.9f;
        }

        private static bool Animated => !ResponseSettings.ReduceFx && CardFeel.MotionScale > 0;

        // A card was picked: the glow in this colour (at its alpha) fades in, the card pops, the band crosses.
        public void Pick(Color glowColour)
        {
            pop.Stop(); fade.Stop();
            card.localScale = Vector3.one;
            glowAlpha = glowColour.a;
            glow.color = glowColour;
            if (!Animated) { Cancel(); return; }
            float seconds = PopSeconds * CardFeel.MotionScale;
            ApplyGlow(0);
            fade = Tween.Custom(this, 0f, 1f, seconds, static (s, t) => s.ApplyGlow(t), Ease.OutCubic, useUnscaledTime: true);
            if (popsCard) pop = Tween.Custom(this, 0f, 1f, seconds, static (s, t) => s.ApplyPop(t), Ease.OutCubic, 2, CycleMode.Yoyo, useUnscaledTime: true);
            Play();
        }

        // The band crosses the card once (a mouse over it on a desktop calls this too). Nothing at a reduced-motion setting.
        public void Play()
        {
            if (!Animated || card == null) return;
            sweep.Stop();
            Measure();
            mask.gameObject.SetActive(true);
            ApplySweep(0);
            sweep = Tween.Custom(this, 0f, 1f, SheenSeconds * CardFeel.MotionScale, static (s, t) => s.ApplySweep(t), Ease.InOutSine, useUnscaledTime: true)
                .OnComplete(this, static s => s.Cancel());
        }

        // No card: nothing glows, nothing moves.
        public void Hide()
        {
            pop.Stop(); fade.Stop();
            card.localScale = Vector3.one;
            glow.color = Color.clear;
            Cancel();
        }

        // Stops the band and puts it away.
        public void Cancel()
        {
            sweep.Stop();
            if (mask != null) mask.gameObject.SetActive(false);
        }

        private void ApplyGlow(float t)
        {
            if (glow == null) return;
            var c = glow.color;
            c.a = glowAlpha * t;
            glow.color = c;
        }

        private void ApplyPop(float t)
        {
            if (card != null) card.localScale = Vector3.one * Mathf.Lerp(1, PopScale, t);
        }

        private void ApplySweep(float t)
        {
            if (band != null) band.anchoredPosition = new Vector2(Mathf.Lerp(-travel, travel, t), 0);
        }
    }
}
