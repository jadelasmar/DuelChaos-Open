using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // Menu: DuelChaos > Sound Tester. A list of every sound event with a Play button, to listen to them in the Editor
    // (no need to start a duel). Show: All / Used / Not used (a sound is "used" when game code refers to its event in
    // Assets/Scripts/View). Search by name, e.g. "jingle". Not-used sounds show their note from Docs/sounds.md when that file exists. Stop silences playback.
    public class SoundTester : EditorWindow
    {
        private enum Show { All, Used, NotUsed }

        private Vector2 scroll;
        private string filter = "";
        private Show show = Show.All;
        private HashSet<string> used;
        private Dictionary<string, string> notes;

        [MenuItem("DuelChaos/Sound Tester")]
        public static void Open() => GetWindow<SoundTester>("Sound Tester");

        private void OnEnable() => Refresh();

        // Which events the game code refers to, and the notes from Docs/sounds.md.
        private void Refresh()
        {
            string all = string.Join("\n", Directory.GetFiles("Assets/Scripts/View", "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.EndsWith("AudioEvents.cs") && !f.Contains("Editor")).Select(File.ReadAllText));
            used = new HashSet<string>(AudioEvents.All.Where(e => all.Contains("AudioEvents." + Pascal(e))));

            notes = new Dictionary<string, string>();
            const string docs = "Docs/sounds.md";
            if (!File.Exists(docs)) return;
            foreach (var line in File.ReadAllLines(docs))
            {
                if (!line.StartsWith("| `")) continue;
                var cells = line.Split('|').Select(c => c.Trim()).ToArray();   // "", event, file, length, licence, note, ""
                if (cells.Length >= 7) notes[cells[1].Trim('`')] = cells[5];
            }
        }

        private static string Pascal(string eventName) =>
            string.Concat(eventName.Split('_').Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));

        private void OnGUI()
        {
            var data = Resources.Load<AudioLibraryData>("AudioLibraryData");
            if (data == null)
            {
                EditorGUILayout.HelpBox("AudioLibraryData is missing. Run DuelChaos > Build Audio Library.", MessageType.Warning);
                return;
            }

            EditorGUILayout.BeginHorizontal();
            show = (Show)EditorGUILayout.EnumPopup("Show", show, GUILayout.Width(220));
            filter = EditorGUILayout.TextField("Search", filter);
            if (GUILayout.Button("Stop", GUILayout.Width(60))) StopAll();
            if (GUILayout.Button("Refresh", GUILayout.Width(70))) Refresh();
            EditorGUILayout.EndHorizontal();
            // On its own line: in a narrow window it would be pushed out of sight at the end of the row above.
            AudioLibrary.LogPlays = EditorGUILayout.ToggleLeft("Log plays: print every sound that plays to the Console", AudioLibrary.LogPlays);

            var shown = data.entries.Where(e => e.clip != null && Matches(e)).ToList();   // a deleted sound leaves no clip: skip it
            int usedCount = data.entries.Count(e => e.clip != null && used.Contains(e.name));
            EditorGUILayout.LabelField($"{shown.Count} shown   ({usedCount} used, {data.entries.Count(e => e.clip != null) - usedCount} not used, {data.entries.Count(e => e.clip != null)} in total)", EditorStyles.miniLabel);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            Draw(shown, "SFX", false);
            Draw(shown, "Music", true);
            EditorGUILayout.EndScrollView();
        }

        private bool Matches(AudioLibraryData.Entry entry)
        {
            bool isUsed = used.Contains(entry.name);
            if (show == Show.Used && !isUsed) return false;
            if (show == Show.NotUsed && isUsed) return false;
            return filter.Length == 0 || entry.name.Contains(filter.ToLowerInvariant());
        }

        // One group (effects, then music); within it the not-used sounds come first so they are easy to find when showing All.
        private void Draw(List<AudioLibraryData.Entry> shown, string title, bool music)
        {
            var group = shown.Where(e => e.music == music).OrderBy(e => used.Contains(e.name)).ThenBy(e => e.name).ToList();
            if (group.Count == 0) return;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField($"{title} ({group.Count})", EditorStyles.boldLabel);
            foreach (var entry in group)
            {
                bool isUsed = used.Contains(entry.name);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Play", GUILayout.Width(50))) Play(entry.clip);
                var oldColour = GUI.contentColor;
                GUI.contentColor = isUsed ? new Color(0.5f, 0.9f, 0.6f) : new Color(1f, 0.7f, 0.4f);
                EditorGUILayout.LabelField(isUsed ? "used" : "NOT used", GUILayout.Width(60));
                GUI.contentColor = oldColour;
                EditorGUILayout.LabelField($"{entry.name}   ({entry.clip.length:0.0} s)", GUILayout.Width(280));
                if (notes.TryGetValue(entry.name, out var note))
                    EditorGUILayout.LabelField(new GUIContent(note, note), EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
            }
        }

        // The Editor's own preview player (internal, so it is reached by reflection; its signature changed between versions).
        private static void Play(AudioClip clip)
        {
            StopAll();
            var util = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
            var method = util.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null)
                         ?? util.GetMethod("PlayClip", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
            if (method == null) { Debug.LogWarning("Sound Tester: this Unity version has no preview player. Select the file in the Project window and press the Play button in the Inspector."); return; }
            method.Invoke(null, new object[] { clip, 0, false });
        }

        private static void StopAll()
        {
            var util = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
            var method = util.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public) ?? util.GetMethod("StopAllClips", BindingFlags.Static | BindingFlags.Public);
            method?.Invoke(null, null);
        }
    }
}
