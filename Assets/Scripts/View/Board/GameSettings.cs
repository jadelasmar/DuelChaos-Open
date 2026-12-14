using System.Collections.Generic;
using UnityEngine;

namespace DuelChaos.View
{
    // The settings that have no other home (the rest: AnimationSpeed, PostFxSettings.Bloom, ResponseSettings, AudioLibrary volumes, RelaySettings), all in
    // PlayerPrefs, applied the moment they change and again at startup (ApplyAtStartup). The Settings screen and the duel read and write them here.
    // Battery saver is a snapshot: switching it on saves the three values it changes and sets them; switching it off puts them back.
    public static class GameSettings
    {
        public const string FrameRateKey = "DuelChaos.FrameRate", FullscreenKey = "DuelChaos.Fullscreen", KeepAwakeKey = "DuelChaos.KeepAwake",
            SaverKey = "DuelChaos.BatterySaver", SaverBackupKey = "DuelChaos.BatterySaverBackup", SoundKey = "DuelChaos.Sound", LogKey = "DuelChaos.ShowLog";

        // Every key this class and "Reset settings" own (a test saves and restores them). The friends key and the decks are not among them.
        public static readonly string[] OwnKeys = { FrameRateKey, FullscreenKey, KeepAwakeKey, SaverKey, SaverBackupKey, SoundKey, LogKey };

        public const int DefaultDuelFps = 60;

        private static bool startupApplied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => startupApplied = false;

        // ---- frame rate, screen ----

        // The frame rate of a duel: 30 or 60. The menus always run at 30 (PowerPolicy).
        public static int DuelFps
        {
            get => PlayerPrefs.GetInt(FrameRateKey, DefaultDuelFps) <= 30 ? 30 : 60;
            set { PlayerPrefs.SetInt(FrameRateKey, value <= 30 ? 30 : 60); PowerPolicy.Refresh(); }
        }

        // A desktop keeps its own frame rate (vsync) until the player picks one.
        public static bool FrameRateSaved => PlayerPrefs.HasKey(FrameRateKey);

        // A phone only: does a duel keep the screen awake? (on, as before.)
        public static bool KeepAwake
        {
            get => PlayerPrefs.GetInt(KeepAwakeKey, 1) == 1;
            set { PlayerPrefs.SetInt(KeepAwakeKey, value ? 1 : 0); PowerPolicy.Refresh(); }
        }

        // A desktop only: fullscreen or windowed. Until the player picks one the window is left as it is.
        public static bool Fullscreen
        {
            get => PlayerPrefs.HasKey(FullscreenKey) ? PlayerPrefs.GetInt(FullscreenKey) == 1 : Screen.fullScreen;
            set { PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0); ApplyFullscreen(value); }
        }

        private static void ApplyFullscreen(bool on)
        {
            if (Application.isMobilePlatform || Application.isEditor) return;
            Screen.fullScreenMode = on ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        // ---- sound and log (the duel's own switches, the same values) ----

        public static bool Sound
        {
            get => PlayerPrefs.GetInt(SoundKey, 1) == 1;
            set { PlayerPrefs.SetInt(SoundKey, value ? 1 : 0); AudioLibrary.SetEnabled(value && DuelController.EffectsEnabled); }
        }

        // The log is an overlay over the board, closed until the LOG button of the left column opens it; this setting only takes the button away.
        public static bool ShowLog
        {
            get => PlayerPrefs.GetInt(LogKey, 1) == 1;
            set => PlayerPrefs.SetInt(LogKey, value ? 1 : 0);
        }

        // ---- battery saver ----

        public static bool BatterySaver => PlayerPrefs.GetInt(SaverKey, 0) == 1;

        // Saves the frame rate, the bloom setting and "reduce shake and flashes", then caps duels at 30, bloom off, reduce on.
        public static void EnableBatterySaver()
        {
            if (BatterySaver) return;
            PlayerPrefs.SetString(SaverBackupKey, $"{DuelFps}|{PostFxSettings.Saved}|{(ResponseSettings.ReduceFx ? 1 : 0)}");
            PlayerPrefs.SetInt(SaverKey, 1);
            PostFxSettings.SetBloom(false);
            ResponseSettings.ReduceFx = true;
            DuelFps = 30;
        }

        // Puts back what Enable saved (the setting the player had, even "none yet").
        public static void DisableBatterySaver()
        {
            if (!BatterySaver) return;
            var backup = Backup();
            PlayerPrefs.SetInt(SaverKey, 0);
            PlayerPrefs.DeleteKey(SaverBackupKey);
            if (backup.valid)
            {
                PostFxSettings.SetSaved(backup.bloom);
                ResponseSettings.ReduceFx = backup.reduce;
                DuelFps = backup.fps;
            }
            else PowerPolicy.Refresh();
        }

        // What the saver changed, from the saved values to the current ones: "Frame rate 30 (was 60) · Bloom off (was on) · Reduce shake and flashes on (was off)".
        // Only the values that really changed. "" when the saver is off.
        public static string SaverChanges(bool compact)
        {
            if (!BatterySaver) return "";
            var b = Backup();
            if (!b.valid) return "";
            var parts = new List<string>();
            if (b.fps != DuelFps) parts.Add($"Frame rate {DuelFps} (was {b.fps})");
            bool bloomThen = b.bloom < 0 ? PostFxSettings.BloomDefault(compact) : b.bloom == 1, bloomNow = PostFxSettings.BloomSetting(compact);
            if (bloomThen != bloomNow) parts.Add($"Bloom {OnOff(bloomNow)} (was {OnOff(bloomThen)})");
            if (b.reduce != ResponseSettings.ReduceFx) parts.Add($"Reduce shake and flashes {OnOff(ResponseSettings.ReduceFx)} (was {OnOff(b.reduce)})");
            return parts.Count == 0 ? "Everything it changes was already set that way." : string.Join("  ·  ", parts);
        }

        private static string OnOff(bool on) => on ? "on" : "off";

        private static (bool valid, int fps, int bloom, bool reduce) Backup()
        {
            var parts = PlayerPrefs.GetString(SaverBackupKey, "").Split('|');
            if (parts.Length == 3 && int.TryParse(parts[0], out int fps) && int.TryParse(parts[1], out int bloom) && int.TryParse(parts[2], out int reduce))
                return (true, fps <= 30 ? 30 : 60, bloom, reduce == 1);
            return (false, DefaultDuelFps, -1, false);
        }

        // ---- startup, reset ----

        // Once per run (a reload for a new window shape must not undo a player's alt-enter): the saved window mode. The frame rate is PowerPolicy's.
        public static void ApplyAtStartup()
        {
            if (startupApplied) return;
            startupApplied = true;
            if (PlayerPrefs.HasKey(FullscreenKey)) ApplyFullscreen(PlayerPrefs.GetInt(FullscreenKey) == 1);
            PowerPolicy.Refresh();
        }

        // Every setting back to its default, applied now. Not the decks, not the relay address or the friends key.
        public static void ResetAll()
        {
            foreach (string key in OwnKeys) PlayerPrefs.DeleteKey(key);
            AnimationSpeed.Index = 0;
            PostFxSettings.SetSaved(-1);
            ResponseSettings.ReduceFx = false;
            ResponseSettings.AskDefault = true;
            AudioLibrary.MusicVolume = AudioLibrary.EffectsVolume = AudioLibrary.UiVolume = 1f;
            AudioLibrary.SetEnabled(DuelController.EffectsEnabled);
            ApplyFullscreen(true);
            PowerPolicy.Refresh();
        }
    }
}
