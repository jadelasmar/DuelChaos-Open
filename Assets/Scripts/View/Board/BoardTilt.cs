using UnityEngine;

namespace DuelChaos.View
{
    // The board is tilted back about its bottom edge and drawn through a perspective camera, so its upper rows recede: they come out smaller and
    // lower on the screen than the flat layout puts them, which leaves an empty strip under the Field slots. FitScale is the scale that brings the
    // top of the board back up to just under the Field slots; everything below it grows with it (the pivot is the bottom edge, so the hand stays put).
    // Pure maths, so the layout tests can check it for every screen shape.
    public static class BoardTilt
    {
        public const float FieldOfView = 30, PlaneDistance = 100;   // the camera the canvas is rendered through (DuelController.UseTiltCamera)
        public const float MaxScale = 1.6f, SideMargin = 16;

        // Where (canvas units from the top of the canvas) the point of the tilted board lies that is `height` above the pivot (the bottom edge of the
        // safe area) in the flat layout, once the board is scaled by `scale` and tilted by `tiltDegrees`.
        public static float ScreenTop(float tiltDegrees, float scale, float height, float canvasHeight, float insetBottom)
        {
            float unit = 2 * PlaneDistance * Mathf.Tan(FieldOfView * Mathf.Deg2Rad / 2) / canvasHeight;   // world units per canvas unit
            float theta = tiltDegrees * Mathf.Deg2Rad, along = height * scale * unit;
            float y = along * Mathf.Cos(theta) - (canvasHeight / 2 - insetBottom) * unit;                  // up from the camera axis
            float z = PlaneDistance + along * Mathf.Sin(theta);
            return canvasHeight / 2 - y * PlaneDistance / z / unit;
        }

        // The biggest scale (1 or more) at which the board's top (`contentTop`, from the top of the board) still shows no lower than `wantedTop` from
        // the top of the safe area, and its widest row (`contentWidth`) still fits `boardWidth`.
        public static float FitScale(float tiltDegrees, float canvasHeight, float insetTop, float insetBottom, float boardHeight,
                                     float contentTop, float wantedTop, float contentWidth, float boardWidth)
        {
            if (tiltDegrees <= 0) return 1;
            float height = boardHeight - contentTop, wanted = insetTop + wantedTop;
            float low = 1, high = MaxScale;
            if (ScreenTop(tiltDegrees, 1, height, canvasHeight, insetBottom) <= wanted) return 1;
            for (int step = 0; step < 24; step++)
            {
                float mid = (low + high) / 2;
                if (ScreenTop(tiltDegrees, mid, height, canvasHeight, insetBottom) > wanted) low = mid; else high = mid;
            }
            float byWidth = (boardWidth - 2 * SideMargin) / Mathf.Max(1, contentWidth);
            return Mathf.Max(1, Mathf.Min(high, byWidth));
        }
    }
}
