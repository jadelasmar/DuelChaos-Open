using PrimeTween;
using UnityEngine;

namespace DuelChaos.View
{
    // How a menu or a start screen comes in: ONE short fade and a small slide up, the same for every screen. It follows the
    // Animation speed (CardFeel.MotionScale) and at Instant (0) the screen is simply there. Called after the screen is shown; calling it again while
    // the last one still runs ends that one first, so a menu that is opened twice quickly never drifts.
    public static class ScreenTransition
    {
        public const float Seconds = 0.18f, Slide = 16f;   // 16 canvas units: about 2 mm on a phone, enough to feel the direction

        public static void In(RectTransform rect)
        {
            var group = rect.GetComponent<CanvasGroup>();
            if (group == null) group = rect.gameObject.AddComponent<CanvasGroup>();
            Tween.CompleteAll(rect);    // (the position is home again before it is read)
            Tween.CompleteAll(group);
            float scale = CardFeel.MotionScale;
            if (scale <= 0) { group.alpha = 1; return; }

            float home = rect.anchoredPosition.y, seconds = Seconds * scale;
            group.alpha = 0;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, home - Slide);
            Tween.Alpha(group, 1f, seconds, Ease.OutCubic, useUnscaledTime: true);
            Tween.UIAnchoredPositionY(rect, home, seconds, Ease.OutCubic, useUnscaledTime: true);
        }
    }
}
