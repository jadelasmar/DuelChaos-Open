namespace DuelChaos.View
{
    // Development only: plays every effect slower so a move can be watched. The menu DuelChaos > Preview sets it (editor only, saved in EditorPrefs);
    // nothing in a build sets it, so there it stays 1. It is not a player setting.
    public static class DevSlowMotion
    {
        // The time multiplier: 1 = normal, 2 = half speed, 4 = a quarter of the speed.
        public static float Factor = 1;

        // The multiplier for a chosen speed (1, 0.5, 0.25). Anything that is not a slowdown is normal speed.
        public static float FromSpeed(float speed) => speed > 0 && speed < 1 ? 1f / speed : 1f;
    }
}
