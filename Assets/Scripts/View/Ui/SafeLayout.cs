using UnityEngine;

namespace DuelChaos.View
{
    // Pure placement maths for the controls that sit against the edges of the Screen root. The root is already the safe area
    // (DuelController.BuildScreen: SafeWidth x SafeHeight, shifted off the notch), so nothing here cuts the insets again.
    public static class SafeLayout
    {
        // The part of the board where a question may appear (coordinates of the root).
        public static Rect BoardArea(Rect root, float boardLeft, float boardWidth) =>
            Rect.MinMaxRect(root.xMin + boardLeft, root.yMin, root.xMin + boardLeft + boardWidth, root.yMax);

        // Top edge (from the top of the root) of the prompt bar: bottom edge of the root, or the board's centre line (centreY, from the top; the middle of the root
        // when it is negative) when it must not cover your hand.
        public static float BarY(float rootHeight, bool centred, float barHeight, float margin, float centreY = -1) =>
            centred ? (centreY >= 0 ? centreY : rootHeight / 2) - barHeight / 2 : rootHeight - barHeight - margin;

        // Left edge and width (coordinates of the root) of the prompt bar: centred on the board, never wider than `maxWidth`; the bar keeps `margin` free at both
        // sides, and so stays clear of the HUD column, which lies outside the board.
        public static (float x, float width) BarSpan(float boardLeft, float boardWidth, float maxWidth, float margin) =>
            (boardLeft + (boardWidth - Mathf.Min(maxWidth, boardWidth - 2 * margin)) / 2, Mathf.Min(maxWidth, boardWidth - 2 * margin));

        // Moves a popup of `size`, held by its `pivot` (0..1) at the point `at`, so that it lies inside `area`.
        public static Vector2 KeepInside(Rect area, Vector2 at, Vector2 size, Vector2 pivot) => new Vector2(
            Mathf.Clamp(at.x, area.xMin + size.x * pivot.x, area.xMax - size.x * (1 - pivot.x)),
            Mathf.Clamp(at.y, area.yMin + size.y * pivot.y, area.yMax - size.y * (1 - pivot.y)));

        // Top edge (from the top of the root) of the pick drawer, which rests on the bottom edge of the root.
        public static float DrawerY(float rootHeight, float drawerHeight) => rootHeight - drawerHeight;
    }
}
