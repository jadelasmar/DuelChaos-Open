namespace DuelChaos.View
{
    // Waits until the screen shape has stayed the same for a moment, so a window being dragged is not rebuilt (or the scene reloaded) on every frame.
    public sealed class ShapeSettle
    {
        public const float Seconds = 0.3f;

        private ScreenMetrics pending;
        private float since = -1;

        // Call every frame while the shape differs from the built one; true once `now` has stayed the same shape for Seconds.
        public bool Settled(ScreenMetrics now, float time)
        {
            if (since < 0 || !now.SameLayoutAs(pending)) { pending = now; since = time; return false; }
            return time - since >= Seconds;
        }

        public void Reset() => since = -1;
    }
}
