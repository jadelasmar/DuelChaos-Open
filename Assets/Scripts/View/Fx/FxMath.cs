using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // How big a moment is. Intensity stays proportional to it (game-feel skill): a draw is small, a summon or a hit on a monster is medium,
    // a direct attack or a big loss of life points is heavy.
    public enum HitTier { Light, Medium, Heavy }

    // The maths of the effects, apart from any scene object so the end states and the limits can be tested (FxMathTests).
    public static class FxMath
    {
        public const int MediumDamage = 800, HeavyDamage = 2000;   // life points lost in one go

        public static HitTier TierOfDamage(int amount) => amount >= HeavyDamage ? HitTier.Heavy : amount >= MediumDamage ? HitTier.Medium : HitTier.Light;

        // Gain is you-colour, loss is danger, and rift light only when the loss is heavy (the critical moment).
        public static Color LifeColour(bool loss, HitTier tier) => !loss ? Palette.You : tier == HitTier.Heavy ? Palette.Rift : Palette.Danger;

        // Whose action it is: your colour for yours, the foe colour for the foe's.
        public static Color SideColour(bool mine) => mine ? Palette.You : Palette.Foe;

        // What an effect did to a card. Refused or hurt is danger (it belongs to neither world), help is the card owner's colour (side), a move
        // that helps no one is neutral.
        public static Color AffectColour(AffectKind kind, Color side)
        {
            switch (kind)
            {
                case AffectKind.Stopped:
                case AffectKind.Negated:
                case AffectKind.Weakened: return Palette.Danger;
                case AffectKind.Boosted:
                case AffectKind.Equipped: return side;
                default: return Palette.Text;
            }
        }

        public static float NumberSize(HitTier tier) => tier == HitTier.Heavy ? 96 : tier == HitTier.Medium ? 64 : 44;   // steps of the type scale

        // How far the number overshoots when it pops in.
        public static float NumberPop(HitTier tier) => tier == HitTier.Heavy ? 1.5f : tier == HitTier.Medium ? 1.3f : 1.15f;

        public static float TraumaOf(HitTier tier) => tier == HitTier.Heavy ? 0.9f : tier == HitTier.Medium ? 0.5f : 0.25f;

        // The shake, in pixels of the screen root: grows with the square of the trauma (small hits are small, big hits are much bigger).
        // Nothing at all when the player asked for fewer shakes and flashes.
        public static float ShakePixels(float trauma, bool compact, bool reduced) =>
            reduced ? 0 : Mathf.Clamp01(trauma) * Mathf.Clamp01(trauma) * (compact ? 9f : 11f);

        // A smooth wobble (not a new random jump every frame): two noise lines read at the clock.
        public static Vector2 ShakeOffset(float pixels, float time) =>
            new Vector2(Mathf.PerlinNoise(time * 31f, 0.17f) - 0.5f, Mathf.PerlinNoise(0.71f, time * 31f) - 0.5f) * (2f * pixels);

        // Fewer pieces on a phone and when effects are reduced; never fewer than 1 when there were some.
        public static int PieceCount(int count, bool compact, bool reduced)
        {
            if (count <= 0) return 0;
            if (compact) count = (count + 1) / 2;
            if (reduced) count = (count + 1) / 2;
            return Mathf.Max(1, count);
        }

        // Flashes stay soft when effects are reduced.
        public const float ReducedFlashAlpha = 0.3f;
        public static float FlashAlpha(float alpha, bool reduced) => reduced ? Mathf.Min(alpha, ReducedFlashAlpha) : alpha;

        // Easing for the effects that run by their own time (the aura of a Spell): slow out, and smooth at both ends.
        public static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);
        public static float EaseIn(float t) => t * t * t;
        public static float EaseInOut(float t) => t * t * (3 - 2 * t);

        // A point on the curved path of a card in flight: a quadratic curve that bulges `lift` pixels upwards. t = 0 is the start, t = 1 the end.
        public static Vector2 ArcPoint(Vector2 from, Vector2 to, float lift, float t)
        {
            Vector2 control = (from + to) * 0.5f + Vector2.up * (lift * 2f);   // (the curve reaches half of the control height)
            float u = 1 - t;
            return u * u * from + 2 * u * t * control + t * t * to;
        }

        // The width of a card that turns over in flight: 1, down to 0 at the half way point, back to 1.
        public static float TurnWidth(float u) => Mathf.Abs(Mathf.Cos(Mathf.Clamp01(u) * Mathf.PI));
    }
}
