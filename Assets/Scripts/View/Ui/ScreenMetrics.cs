using UnityEngine;

namespace DuelChaos.View
{
    // The one place that knows how big the screen is: the canvas size in canvas units, the four safe-area insets and whether the touch settings are used.
    // CanvasScaler is Scale With Screen Size, match mode Expand: the reference is stretched to the screen's shape and never smaller than the
    // reference, so a wider screen has more width and a taller one more height. Touch (Compact) uses 1280 x 720 (1.5 pixels per unit on a 1080p phone); a desktop uses
    // LayoutTuning.desktop, 1600 x 900 (Jad, 2026-11-17: the one 1280 x 720 reference of 2026-11-16 left no room for a square art box in the card viewer).
    // Compact otherwise changes no layout; it stands for touch (tap sizes, no hover, the keyboard bar), the lighter effects budget and keep-awake.
    // Of() is a pure function (tests feed it any shape); Current reads the real screen.
    public readonly struct ScreenMetrics
    {
        // The Compact (touch) reference. A desktop has its own, LayoutTuning.desktop (1600 x 900): the 720-unit canvas has no room for the wide card viewer (Jad, 2026-11-17).
        public const float ReferenceWidth = 1280, ReferenceHeight = 720;
        // Preview of the touch settings (or the mouse ones) in the Editor; null = touch on a mobile platform. The screen shape cannot decide it:
        // a 2400 x 1080 phone and a 2400 x 1080 monitor look the same, and Screen.dpi is wrong on desktop (it reported 480 in the Editor on a desktop PC).
        public static bool? CompactOverride;
        // Preview of a notch or rounded corners in the Editor, in screen pixels (y from the bottom): the safe area of the device you pretend to be. null = the real one.
        public static Rect? SafeAreaOverride;

        // Domain reload is off for Play mode, so a preview set in one Play session would stay for the next ones: every Play starts without them.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPreviews()
        {
            CompactOverride = null;
            SafeAreaOverride = null;
        }

        // The reference resolution the CanvasScaler is given (DuelController sets it when it builds the screen).
        public static Vector2 ReferenceResolution(bool compact)
        {
            if (compact) return new Vector2(ReferenceWidth, ReferenceHeight);
            var desktop = LayoutTuning.Current.desktop;
            return new Vector2(desktop.referenceWidth, desktop.referenceHeight);
        }

        public readonly float Scale;                       // screen pixels per canvas unit
        public readonly float FullWidth, Height;           // the whole canvas, the strips outside the safe area included
        public readonly float InsetLeft, InsetTop, InsetRight, InsetBottom;   // the safe area's margins in canvas units
        public readonly bool Compact;

        // The room the controls may use: the canvas without the insets. It can be smaller than the reference (a phone with a notch and a home bar in
        // the 16:9 reference has 1660 x 1022): the layouts are made for any size, not for the reference.
        public float SafeWidth => FullWidth - InsetLeft - InsetRight;
        public float SafeHeight => Height - InsetTop - InsetBottom;
        // How far (canvas units) the middle of the safe area lies right of the middle of the canvas.
        public float ShiftX => (InsetLeft - InsetRight) / 2;
        // ...and how far (canvas units) the middle of the safe area lies above the middle of the canvas.
        public float ShiftY => (InsetBottom - InsetTop) / 2;

        // Would the views laid out for `other` still fit this screen? (A few units of difference are not a new shape.)
        public bool SameLayoutAs(ScreenMetrics other) =>
            Compact == other.Compact && Near(FullWidth, other.FullWidth) && Near(Height, other.Height)
            && Near(InsetLeft, other.InsetLeft) && Near(InsetTop, other.InsetTop) && Near(InsetRight, other.InsetRight) && Near(InsetBottom, other.InsetBottom);

        private static bool Near(float a, float b) => Mathf.Abs(a - b) < 2;

        private ScreenMetrics(float scale, float fullWidth, float height, float left, float top, float right, float bottom, bool compact)
        {
            Scale = scale;
            FullWidth = fullWidth; Height = height;
            InsetLeft = left; InsetTop = top; InsetRight = right; InsetBottom = bottom;
            Compact = compact;
        }

        // screenWidth x screenHeight in pixels; safeArea in screen pixels, y from the bottom (Screen.safeArea).
        public static ScreenMetrics Of(float screenWidth, float screenHeight, Rect safeArea, bool compact)
        {
            var reference = ReferenceResolution(compact);
            if (screenWidth <= 0 || screenHeight <= 0) return new ScreenMetrics(1, reference.x, reference.y, 0, 0, 0, 0, compact);
            float scale = Mathf.Min(screenWidth / reference.x, screenHeight / reference.y);
            return new ScreenMetrics(scale,
                Mathf.Max(reference.x, screenWidth / scale), Mathf.Max(reference.y, screenHeight / scale),
                safeArea.xMin / scale, (screenHeight - safeArea.yMax) / scale, (screenWidth - safeArea.xMax) / scale, safeArea.yMin / scale, compact);
        }

        // The real screen. The Editor's Game view can report a safe area of the whole editor window (2898 x 1440 on a 1920 x 1080 view), so it is cut to the screen.
        public static ScreenMetrics Current
        {
            get
            {
                float w = Screen.width, h = Screen.height;
                var s = Screen.safeArea;
                var safe = SafeAreaOverride ?? Rect.MinMaxRect(Mathf.Max(0, s.xMin), Mathf.Max(0, s.yMin), Mathf.Min(w, s.xMax), Mathf.Min(h, s.yMax));
                return Of(w, h, safe, CompactOverride ?? Application.isMobilePlatform);
            }
        }
    }
}
