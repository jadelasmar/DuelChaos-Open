using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // Menu DuelChaos > Preview: pretend to be a phone (the Compact layout) or a device with a notch, without a device. The two switches are saved in
    // EditorPrefs and set the static overrides of ScreenMetrics at the start of every Play (ScreenMetrics clears them then); they also apply at once while
    // playing. Editor only: nothing of this is in a build.
    public static class PreviewMenu
    {
        private const string CompactKey = "DuelChaos.Preview.Compact", NotchKey = "DuelChaos.Preview.Notch";
        private const string CompactPath = "DuelChaos/Preview/Phone layout (Compact)", NotchPath = "DuelChaos/Preview/Notch";
        private const string SlowKey = "DuelChaos.Preview.Slow", Slow50Path = "DuelChaos/Preview/Slow motion 0.5x", Slow25Path = "DuelChaos/Preview/Slow motion 0.25x";

        // An iPhone 13 Pro in landscape (2532 x 1170): the notch takes 141 px on each side, the home bar 63 px at the bottom. As fractions of the screen,
        // so the preview keeps its shape when the Game view is resized.
        private const float NotchSide = 141f / 2532f, HomeBar = 63f / 1170f;

        // The safe area (screen pixels, y from the bottom) of the pretend device.
        public static Rect NotchSafeArea(float width, float height) =>
            Rect.MinMaxRect(width * NotchSide, height * HomeBar, width * (1 - NotchSide), height);

        // true = pretend; false = null, so the real platform and the real safe area decide again.
        public static void Apply(bool compact, bool notch, float width, float height)
        {
            ScreenMetrics.CompactOverride = compact ? true : (bool?)null;
            ScreenMetrics.SafeAreaOverride = notch ? NotchSafeArea(width, height) : (Rect?)null;
        }

        private static Vector2 lastScreen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]   // after ScreenMetrics cleared its overrides (SubsystemRegistration)
        private static void OnPlay()
        {
            DevSlowMotion.Factor = DevSlowMotion.FromSpeed(EditorPrefs.GetFloat(SlowKey, 1f));
            ApplySaved();   // before the scene starts: the first screen (the start screen) is built with the preview already on
            lastScreen = new Vector2(Screen.width, Screen.height);
            EditorApplication.update -= Follow;
            EditorApplication.update += Follow;
        }

        // The Game view can be resized while playing: the notch follows its shape.
        private static void Follow()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Follow; return; }
            var screen = new Vector2(Screen.width, Screen.height);
            if (screen == lastScreen) return;
            lastScreen = screen;
            FollowResize(EditorPrefs.GetBool(NotchKey, false), screen.x, screen.y);
        }

        // A resize only moves the notch, and only when the notch preview is on. It must not touch CompactOverride (or a SafeAreaOverride nobody asked for):
        // a Play test sets those itself, and a Game view that changed size in the middle of a walk used to reset them (FusionPlayTests flaked on it).
        public static void FollowResize(bool notch, float width, float height)
        {
            if (notch) ScreenMetrics.SafeAreaOverride = NotchSafeArea(width, height);
        }

        private static void ApplySaved() =>
            Apply(EditorPrefs.GetBool(CompactKey, false), EditorPrefs.GetBool(NotchKey, false), Screen.width, Screen.height);

        private static void Toggle(string key)
        {
            EditorPrefs.SetBool(key, !EditorPrefs.GetBool(key, false));
            if (EditorApplication.isPlaying) ApplySaved();
        }

        [MenuItem(CompactPath)] private static void ToggleCompact() => Toggle(CompactKey);
        [MenuItem(NotchPath)] private static void ToggleNotch() => Toggle(NotchKey);

        // Slow motion for development: every effect plays at half or a quarter of its speed (one choice at a time; choosing it again goes back to normal).
        // Saved in EditorPrefs and applied at once while playing. It is not a player setting and nothing of it is in a build.
        private static void ToggleSlow(float speed)
        {
            bool already = Mathf.Approximately(EditorPrefs.GetFloat(SlowKey, 1f), speed);
            EditorPrefs.SetFloat(SlowKey, already ? 1f : speed);
            DevSlowMotion.Factor = DevSlowMotion.FromSpeed(already ? 1f : speed);
        }

        [MenuItem(Slow50Path)] private static void Slow50() => ToggleSlow(0.5f);
        [MenuItem(Slow25Path)] private static void Slow25() => ToggleSlow(0.25f);
        [MenuItem(Slow50Path, true)] private static bool Slow50Checked() { Menu.SetChecked(Slow50Path, Mathf.Approximately(EditorPrefs.GetFloat(SlowKey, 1f), 0.5f)); return true; }
        [MenuItem(Slow25Path, true)] private static bool Slow25Checked() { Menu.SetChecked(Slow25Path, Mathf.Approximately(EditorPrefs.GetFloat(SlowKey, 1f), 0.25f)); return true; }

        [MenuItem(CompactPath, true)] private static bool CompactChecked() { Menu.SetChecked(CompactPath, EditorPrefs.GetBool(CompactKey, false)); return true; }
        [MenuItem(NotchPath, true)] private static bool NotchChecked() { Menu.SetChecked(NotchPath, EditorPrefs.GetBool(NotchKey, false)); return true; }
    }
}
