using System.Collections.Generic;
using UnityEngine;

namespace DuelChaos.View
{
    // The one place that plays sounds, by event name (the names in AudioEvents, which match Assets/Audio/audio_map.csv):
    //   AudioLibrary.Play(AudioEvents.CardDraw);       // a short effect
    //   AudioLibrary.PlayMusic(AudioEvents.Duel1);     // background music (crossfades from the previous track)
    // It is a singleton that survives scene changes (DontDestroyOnLoad) and is made the first time it is used.
    // It loads the clips from Assets/Resources/AudioLibraryData.asset (menu DuelChaos > Build Audio Library). Without that asset every event is silent,
    // and quietly so: the public game ships with no sounds (AudioSilenceTests).
    // Sounds never block anything: playing returns at once, and no animation waits for a sound to end.
    //
    // Three volume sliders (saved): Music, Effects, UI. UI sounds are the menu sounds listed in UiEvents.
    // Which music plays when is decided by MusicDirector; this class only plays what it is told.
    public class AudioLibrary : MonoBehaviour
    {
        // ---- Tweak here ----
        private const float SfxBase = 0.6f, MusicBase = 0.3f;     // loudness at slider 100%
        private const float EndFade = 0.05f;                       // short fade at the end of a trimmed effect, so it does not click
        private const float CapFade = 0.15f;                       // fade at the end of a sound that was cut short by a cap
        private const float UiCapSeconds = 0.5f;                   // any UI sound longer than this is cut to this length
        public const float UiCooldown = 0.1f;                      // the same UI sound is ignored this soon after it started
        public const float CrossfadeSeconds = 1.5f;                // music changes fade over this long
        private const int VoiceCount = 12;

        // Menu sounds: they follow the UI slider and do not restart while already playing.
        private static readonly HashSet<string> UiEvents = new HashSet<string>
        {
            AudioEvents.Cursor, AudioEvents.Confirm, AudioEvents.ErrorCannot, AudioEvents.CardPick, AudioEvents.Cancel, AudioEvents.Target,
        };

        // Longest time an effect may play, in seconds (it fades out over CapFade). Change a number here to change a sound; add a line for a new one.
        // UI sounds not listed here are capped at UiCapSeconds. Effects not listed play to the end of their audible part.
        public static readonly Dictionary<string, float> MaxSeconds = new Dictionary<string, float>
        {
            { AudioEvents.Cursor, 0.4f },
            { AudioEvents.CardSet, 0.8f },
            { AudioEvents.CardDestroyed, 1.5f },
            { AudioEvents.Cancel, 0.3f },
            { AudioEvents.Decide, 1.0f },
        };

        // The cap for an event in seconds, or 0 for none.
        public static float CapFor(string eventName)
        {
            if (MaxSeconds.TryGetValue(eventName, out float cap)) return cap;
            return UiEvents.Contains(eventName) ? UiCapSeconds : 0f;
        }

        public const string MusicKey = "DuelChaos.VolumeMusic", EffectsKey = "DuelChaos.VolumeEffects", UiKey = "DuelChaos.VolumeUi";

        // Off = silent (the Sound setting, and tests).
        public static bool Enabled = true;

        // Debug aid: log every sound that plays (or is skipped) to the Console, with the time. Switch it on from the Sound Tester
        // window ("Log plays") or set it in code. Off by default so the Console stays quiet.
        private const string LogKey = "DuelChaos.LogSounds";   // saved, so it survives entering Play mode
        public static bool LogPlays
        {
            get => PlayerPrefs.GetInt(LogKey, 0) == 1;
            set => PlayerPrefs.SetInt(LogKey, value ? 1 : 0);
        }
        private static void Log(string text) { if (LogPlays) Debug.Log($"[Sound {Time.unscaledTime:0.00}s] {text}"); }

        private static float musicVolume = -1, effectsVolume = -1, uiVolume = -1;
        public static float MusicVolume { get => Volume(ref musicVolume, MusicKey); set => SetVolume(ref musicVolume, MusicKey, value); }
        public static float EffectsVolume { get => Volume(ref effectsVolume, EffectsKey); set => SetVolume(ref effectsVolume, EffectsKey, value); }
        public static float UiVolume { get => Volume(ref uiVolume, UiKey); set => SetVolume(ref uiVolume, UiKey, value); }

        private static float Volume(ref float field, string key)
        {
            if (field < 0) field = PlayerPrefs.GetFloat(key, 1f);
            return field;
        }

        private static void SetVolume(ref float field, string key, float value)
        {
            field = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(key, field);
        }

        // Should a UI sound play now? Not within the cooldown of its last start, and not while it is still playing.
        public static bool UiGateAllows(float now, float lastStart, bool stillPlaying) => now - lastStart >= UiCooldown && !stillPlaying;

        private class Voice
        {
            public AudioSource source;
            public string name;
            public float endTime, baseVolume, fade;
        }

        private static AudioLibrary instance;
        private readonly Dictionary<string, AudioLibraryData.Entry> entries = new Dictionary<string, AudioLibraryData.Entry>();
        private readonly List<Voice> voices = new List<Voice>();
        private readonly Dictionary<string, float> lastStart = new Dictionary<string, float>();
        private AudioSource musicA, musicB;
        private AudioSource musicNow, musicBefore;
        private float crossfade = 1;
        private float trackVolume = 1;

        // Null outside Play: the track of a finished Play session must not leak into an EditMode run (domain reload is off, the static outlives Play).
        private static string currentMusic;
        public static string CurrentMusic { get => Application.isPlaying ? currentMusic : null; private set => currentMusic = value; }

        // Domain reload is off: the singleton object is destroyed when Play stops, but these statics stay. Every Play starts without them.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            CurrentMusic = null;
            lastCardMove = -1;
        }

        private static AudioLibrary Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("AudioLibrary");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<AudioLibrary>();
                instance.Setup();
                return instance;
            }
        }

        // The listener this library added itself. When a scene with its own listener (the duel camera) is loaded later, ours is removed: two listeners warn.
        private AudioListener ownListener;

        private void OnEnable() => UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (ownListener == null) return;
            foreach (var listener in FindObjectsByType<AudioListener>())
            {
                if (listener == ownListener) continue;
                Destroy(ownListener);
                ownListener = null;
                return;
            }
        }

        private AudioSource NewSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            return source;
        }

        private void Setup()
        {
            for (int i = 0; i < VoiceCount; i++)
                voices.Add(new Voice { source = NewSource(false) });
            musicA = NewSource(true);
            musicB = NewSource(true);
            musicNow = musicA;
            musicBefore = musicB;

            // Unity plays no sound at all without an AudioListener (normally on the camera): add one if a scene has none.
            if (FindAnyObjectByType<AudioListener>() == null)
                ownListener = gameObject.AddComponent<AudioListener>();

            var data = Resources.Load<AudioLibraryData>("AudioLibraryData");
            if (data == null)
            {
                Log("Resources/AudioLibraryData is missing: every event is silent (the game ships without sounds; DuelChaos > Build Audio Library adds them).");
                return;
            }
            foreach (var entry in data.entries)
                if (entry.clip != null) entries[entry.name] = entry;
        }

        public static bool Has(string eventName) => Instance.entries.ContainsKey(eventName);

        public static AudioClip Get(string eventName) => Instance.entries.TryGetValue(eventName, out var e) ? e.clip : null;

        public static IEnumerable<string> Names => Instance.entries.Keys;

        // ---------------- Effects ----------------

        // A short sound over whatever else is playing: only the audible part of the clip, with a short fade at the end.
        // Returns false for an unknown name (and logs it). UI sounds are skipped when they would restart (see UiGateAllows).
        public static bool Play(string eventName, float volume = 1f)
        {
            if (!Application.isPlaying) return false;   // an EditMode test: the singleton survives scene changes, which only a running game has
            if (!Instance.entries.TryGetValue(eventName, out var entry))
            {
                Log($"no sound for event '{eventName}' (silent)");
                return false;
            }
            if (Enabled) Instance.PlayVoice(entry, volume);
            else Log(eventName + " (Sound is off)");
            return true;
        }

        // A card physically moves and no more specific sound covers it: one of the five card_move sounds, never the same one twice in a row.
        private static readonly string[] CardMoves =
            { AudioEvents.CardMove1, AudioEvents.CardMove2, AudioEvents.CardMove3, AudioEvents.CardMove4, AudioEvents.CardMove5 };
        private static int lastCardMove = -1;

        public static void PlayCardMove()
        {
            int pick = UnityEngine.Random.Range(0, CardMoves.Length - 1);   // one less than the choices: skipping the last one keeps the picks fair
            if (pick >= lastCardMove && lastCardMove >= 0) pick++;
            lastCardMove = pick;
            Play(CardMoves[pick]);
        }

        // Plays a sound after a pause, without holding anything up (the wait runs on the library, not on the caller).
        public static void PlayDelayed(string eventName, float seconds, float volume = 1f)
        {
            if (seconds <= 0) { Play(eventName, volume); return; }
            if (!Application.isPlaying) return;
            Instance.StartCoroutine(Instance.PlayAfter(eventName, seconds, volume));
        }

        private System.Collections.IEnumerator PlayAfter(string eventName, float seconds, float volume)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Play(eventName, volume);
        }

        // Ends an effect that still plays, with the short end fade (cut short before its sound is over).
        public static void FadeOut(string eventName)
        {
            if (!Application.isPlaying || instance == null) return;
            float end = Time.unscaledTime + EndFade;
            foreach (var voice in instance.voices)
                if (voice.name == eventName && voice.source.isPlaying && voice.endTime > end) { voice.endTime = end; voice.fade = EndFade; }
        }

        private void PlayVoice(AudioLibraryData.Entry entry, float volume)
        {
            bool ui = UiEvents.Contains(entry.name);
            float now = Time.unscaledTime;
            if (ui)
            {
                float last = lastStart.TryGetValue(entry.name, out float found) ? found : -10f;
                bool playing = voices.Exists(v => v.name == entry.name && v.source.isPlaying);
                if (!UiGateAllows(now, last, playing)) { Log($"{entry.name} skipped (UI gate)"); return; }
            }
            lastStart[entry.name] = now;
            Log(entry.name);

            // A free voice, or (when all are busy) the one that will end first.
            Voice voice = voices.Find(v => !v.source.isPlaying);
            if (voice == null)
            {
                voice = voices[0];
                foreach (var v in voices)
                    if (v.endTime < voice.endTime) voice = v;
            }

            float end = entry.trimEnd > 0 ? entry.trimEnd : entry.clip.length;
            float length = end - entry.trimStart, cap = CapFor(entry.name);
            bool capped = cap > 0 && length > cap;
            voice.name = entry.name;
            voice.baseVolume = SfxBase * (ui ? UiVolume : EffectsVolume) * volume;
            voice.fade = capped ? CapFade : EndFade;
            voice.endTime = now + (capped ? cap : length);
            voice.source.clip = entry.clip;
            voice.source.time = Mathf.Min(entry.trimStart, entry.clip.length - 0.01f);
            voice.source.volume = voice.baseVolume;
            voice.source.Play();
        }

        // ---------------- Music ----------------

        // Background music. The same track twice in a row is not restarted; a new track fades in while the old one fades out.
        // loop = false for the win / lose jingles.
        public static void PlayMusic(string eventName, bool loop = true, float volume = 1f)
        {
            if (!Application.isPlaying) return;   // an EditMode test: the singleton only exists in a running game (DontDestroyOnLoad throws outside Play)
            var clip = Get(eventName);
            if (clip == null)
            {
                Log($"no music for event '{eventName}' (silent)");
                return;
            }
            CurrentMusic = eventName;
            Log("music " + eventName + (Enabled ? "" : " (Sound is off)"));
            if (!Enabled) return;
            Instance.StartTrack(clip, loop, volume);
        }

        private void StartTrack(AudioClip clip, bool loop, float volume)
        {
            if (musicNow.isPlaying && musicNow.clip == clip && musicNow.loop == loop) return;

            musicBefore.Stop();
            (musicNow, musicBefore) = (musicBefore, musicNow);   // the track that was playing now fades out
            musicNow.clip = clip;
            musicNow.loop = loop;
            musicNow.time = 0;
            musicNow.volume = 0;
            musicNow.Play();
            trackVolume = volume;
            crossfade = 0;
        }

        // After the sound was switched off and on again: start the music that was meant to play.
        public static void ResumeMusic()
        {
            if (Application.isPlaying && CurrentMusic != null && Enabled && !Instance.musicNow.isPlaying) PlayMusic(CurrentMusic);
        }

        // Switching sound off silences everything at once (the track name is remembered for ResumeMusic).
        public static void SetEnabled(bool on)
        {
            Enabled = on;
            if (!on && instance != null)
            {
                instance.musicA.Stop();
                instance.musicB.Stop();
                foreach (var v in instance.voices) v.source.Stop();
            }
            else ResumeMusic();
        }

        // ---------------- Every frame ----------------

        private void Update()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;

            // Trimmed effects: fade out the last moments, then stop.
            foreach (var v in voices)
            {
                if (!v.source.isPlaying) continue;
                float left = v.endTime - now;
                if (left <= 0) v.source.Stop();
                else if (left < v.fade) v.source.volume = v.baseVolume * (left / v.fade);
            }

            // Music: crossfade.
            crossfade = Mathf.Min(1, crossfade + dt / CrossfadeSeconds);
            float level = MusicBase * MusicVolume;
            if (musicNow.isPlaying) musicNow.volume = level * trackVolume * crossfade;
            if (musicBefore.isPlaying)
            {
                musicBefore.volume = level * (1 - crossfade);
                if (crossfade >= 1) musicBefore.Stop();
            }
        }
    }
}
