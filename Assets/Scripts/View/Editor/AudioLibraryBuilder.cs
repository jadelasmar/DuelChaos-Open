using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // Menu: DuelChaos > Build Audio Library.
    // Reads Assets/Audio/audio_map.csv (one row per sound: event, file, category, ...) and saves every clip, by event name, in
    // Assets/Resources/AudioLibraryData.asset. For short effects it also measures the silence at the start and the tail at
    // the end, so the game can play only the audible part (the WAV files are never edited). Safe to run again.
    // Also runs as part of DuelChaos > Build Duel UI.
    public static class AudioLibraryBuilder
    {
        private const string MapPath = "Assets/Audio/audio_map.csv";
        private const string DataPath = "Assets/Resources/AudioLibraryData.asset";

        // "Quiet" = every sample below this fraction of full volume. A little room is kept around the audible part.
        private const float QuietLevel = 0.01f;
        private const float KeepBefore = 0.01f, KeepAfter = 0.05f;

        [MenuItem("DuelChaos/Build Audio Library")]
        public static void Build()
        {
            var map = AssetDatabase.LoadAssetAtPath<TextAsset>(MapPath);
            if (map == null)
            {
                Debug.Log("DuelChaos: no " + MapPath + ": the game has no sounds, every event stays silent (no audio library built).");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            var data = AssetDatabase.LoadAssetAtPath<AudioLibraryData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<AudioLibraryData>();
                AssetDatabase.CreateAsset(data, DataPath);
            }

            var entries = new List<AudioLibraryData.Entry>();
            var missing = new List<string>();
            int trimmed = 0, untrimmable = 0;
            var lines = map.text.Split('\n');
            for (int i = 1; i < lines.Length; i++)   // line 0 is the header
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                var cells = line.Split(',');         // event,file,category,... (the first three never contain commas)
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + cells[1]);
                if (clip == null) { missing.Add(cells[1]); continue; }

                var entry = new AudioLibraryData.Entry { name = cells[0], clip = clip, music = cells[2] == "Music" };
                if (!entry.music)   // music is streamed from disk: its samples cannot be read here, and its tails are part of the song
                {
                    if (Measure(clip, out entry.trimStart, out entry.trimEnd)) trimmed++;
                    else untrimmable++;
                }
                entries.Add(entry);
            }

            data.entries = entries.ToArray();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log($"DuelChaos: audio library built with {entries.Count} sounds ({trimmed} effects trimmed, {untrimmable} left whole).");
            if (missing.Count > 0)
                Debug.LogError("DuelChaos: audio files missing: " + string.Join(", ", missing));
        }

        // Finds where the audible part of a clip starts and ends (in seconds). false = the samples could not be read.
        private static bool Measure(AudioClip clip, out float start, out float end)
        {
            start = end = 0;
            var samples = new float[clip.samples * clip.channels];
            if (!clip.GetData(samples, 0)) return false;

            int first = -1, last = -1;
            for (int i = 0; i < samples.Length; i++)
            {
                if (Mathf.Abs(samples[i]) < QuietLevel) continue;
                if (first < 0) first = i;
                last = i;
            }
            if (first < 0) return false;   // all silent: leave it alone

            float perSample = 1f / (clip.frequency * clip.channels);
            start = Mathf.Max(0, first * perSample - KeepBefore);
            end = Mathf.Min(clip.length, last * perSample + KeepAfter);
            return true;
        }
    }
}
