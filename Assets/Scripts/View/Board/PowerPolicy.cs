using UnityEngine;

namespace DuelChaos.View
{
    // Frame rate and screen timeout on a phone. A menu draws almost nothing, so it runs at 30 fps and lets the screen go dark like any app; a duel runs at the
    // player's frame rate (60, or 30 with Frame rate or Battery saver in Settings) and keeps the screen awake unless "Keep the screen awake" is off. A network session (hosting, waiting for a friend, the lobby) keeps the screen awake in the menu too: a phone that goes to sleep
    // drops the connection. Decide is a pure function; Apply only touches Unity on a mobile platform (a desktop keeps its own settings).
    public static class PowerPolicy
    {
        public const int MenuFps = 30, DuelFps = 60;

        public readonly struct Setting
        {
            public readonly int Fps;
            public readonly bool KeepAwake;
            public Setting(int fps, bool keepAwake) { Fps = fps; KeepAwake = keepAwake; }
        }

        public static bool InDuel { get; private set; }
        public static Setting Current { get; private set; } = Decide(false, false);   // the last decision, also on a desktop (tests read it)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { InDuel = false; Current = Decide(false, false); }

        public static Setting Decide(bool inDuel, bool sessionOpen, int duelFps = DuelFps, bool keepAwake = true) =>
            inDuel ? new Setting(duelFps, keepAwake) : new Setting(MenuFps, sessionOpen);

        // The screen the player is on changed (menu or duel).
        public static void Enter(bool inDuel)
        {
            InDuel = inDuel;
            Refresh();
        }

        // Also called when a network session opens or closes.
        public static void Refresh()
        {
            Current = Decide(InDuel, NetSession.Current != null, GameSettings.DuelFps, GameSettings.KeepAwake);
            if (Application.isMobilePlatform || (GameSettings.FrameRateSaved && !Application.isEditor)) Application.targetFrameRate = Current.Fps;   // (a desktop keeps vsync until the player picks a rate)
            if (!Application.isMobilePlatform) return;
            Screen.sleepTimeout = Current.KeepAwake ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }
    }
}
