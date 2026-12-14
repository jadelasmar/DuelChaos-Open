using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Every field of LayoutTuning must DO something. Two tests:
    //  - EveryFieldIsReadByTheCode (fast, in the normal run): the field name appears in View code outside LayoutTuning itself.
    //  - EveryFieldMovesSomething (Explicit, one case per group): set to another value inside its Range, some rect (or font size) must move. Pure layouts are
    //    tried field by field (milliseconds). A built screen is built ONCE per batch: all still-unproven fields of the group are changed together and, if
    //    anything moved, the batch is split in halves until each field stands alone (group testing, ~log n builds per field that moves something).
    //    A field a batch could not prove is retried alone on the pure layouts and on every screen of the group. Each case has a wall-clock limit that fails
    //    the case with the partial report, so a slow screen can never hold the editor for an hour again.
    public class LayoutTuningWiringTests
    {
        private const int LimitSeconds = 110;

        private static readonly (string name, int w, int h)[] Shapes = { ("1920x1080", 1920, 1080), ("1280x720", 1280, 720) };

        // group -> screens that can show it; groups in PureGroups are tried on the pure layouts first.
        private static readonly Dictionary<string, string[]> Home = new Dictionary<string, string[]>
        {
            ["board"] = new string[0], ["hand"] = new string[0],
            ["leftColumn"] = new[] { "GearMenu", "PromptYesNo", "LogOpen", "Toast", "ViewerCard" }, ["topBar"] = new[] { "GearMenu" },
            ["prompts"] = new[] { "PromptYesNo", "PromptPickFromPile", "PileBrowser", "ActionMenu", "PromptPickFromHand", "PromptOptions", "PromptChain", "SurrenderDialog" },
            ["menus"] = new[] { "LanLobby", "EndScreen" }, ["mainMenu"] = new[] { "StartScreen" },
            ["play"] = new[] { "LanLobby", "OnlineMenu" }, ["settings"] = new[] { "StartSettings", "SettingsAbout", "SettingsTallest", "GearMenu" },
            ["lobby"] = new[] { "LanLobbyRoom", "LanLobbyDeckList", "OnlineLobbyHost" },
            ["deckBuilder"] = new[] { "DeckBuilder", "DeckBuilderDeckMenu", "DeckBuilderDelete" },
            ["text"] = new[] { "StartScreen", "DeckBuilder" }, ["touch"] = new[] { "PromptPickFromHand", "PileBrowser", "ActionMenu", "GearMenu", "ViewerCard" },
            ["desktop"] = new[] { "ViewerCard", "GearMenu" },
        };

        // Screens the coverage list does not have: states that only show after an action.
        private static readonly Dictionary<string, Func<ScreenCoverageTests.Screens, RectTransform[]>> Extra = new Dictionary<string, Func<ScreenCoverageTests.Screens, RectTransform[]>>
        {
            ["LogOpen"] = s => { s.Rig.Hud.SetLogExpanded(true); return new RectTransform[0]; },
            ["Toast"] = s =>
            {
                float motion = CardFeel.MotionScale;
                CardFeel.MotionScale = 0;   // (no nested fade tweens: OneLayoutTests.Collect completes every tween of the screen)
                try { s.Rig.Hud.Toast("Not now.", log: false); } finally { CardFeel.MotionScale = motion; }
                return new RectTransform[0];
            },
            ["PromptChain"] = s =>
            {
                var cards = s.Engine.ActiveSeat.Hand.Take(3).ToList();
                s.Prompts().Show(Prompt.ChooseCards(s.Engine.ActiveSeat, "Respond to the chain?", cards, 0, 1), s.Engine, true, _ => true);
                return new RectTransform[0];
            },
            ["SettingsAbout"] = s => { new SettingsScreen(s.Screen, 3, () => { }).Select(SettingsScreen.Categories.Length - 1); return new RectTransform[0]; },
            ["SettingsTallest"] = s =>
            {
                var screen = new SettingsScreen(s.Screen, 3, () => { });
                int tallest = Enumerable.Range(0, SettingsScreen.Categories.Length).OrderByDescending(i => screen.Page(i).sizeDelta.y).First();
                screen.Select(tallest);
                return new RectTransform[0];
            },
            ["ViewerCard"] = s =>
            {
                s.Rig.Hud.ShowInViewer(new ViewerInfo { Chip = "YOUR HAND", ChipColour = Color.cyan, Name = "Ashen Herald", TypeText = "[ Monster / Effect ]",
                    Card = new Card("Ashen Herald", 7, 2500, 2100), Accent = Color.cyan, Description = "A test description." });
                return new RectTransform[0];
            },
        };

        private static Func<ScreenCoverageTests.Screens, RectTransform[]> OpenOf(string screen) =>
            Extra.TryGetValue(screen, out var extra) ? extra : ScreenCoverageTests.All.First(a => a.name == screen).open;

        private static readonly HashSet<string> PureGroups = new HashSet<string> { "board", "hand", "mainMenu", "deckBuilder" };

        private sealed class Entry
        {
            public string Name; public object Group; public FieldInfo Field; public int Index; public float Current, Min, Max; public bool Integer;
            public string Proof;

            public float? Variant(int v)
            {
                float raw = v == 0 ? Mathf.Lerp(Current, Max, 0.5f) : v == 1 ? Mathf.Lerp(Current, Min, 0.5f) : v == 2 ? Max : Min;
                float value = Integer ? Mathf.Round(raw) : raw;
                return Mathf.Abs(value - Current) > 0.001f ? value : (float?)null;
            }

            public void Set(float value)
            {
                if (Index >= 0) ((float[])Field.GetValue(Group))[Index] = value;
                else if (Integer) Field.SetValue(Group, (int)value);
                else Field.SetValue(Group, value);
            }

            public void Restore() => Set(Current);
        }

        private LayoutTuning tuning;
        private readonly Stopwatch clock = new Stopwatch();
        private string reportPath;

        [TearDown] public void TearDown() { LayoutTuning.Override = null; if (tuning != null) UnityEngine.Object.DestroyImmediate(tuning); }

        // ---- fast guard -------------------------------------------------------------------------------------------------------------------------------

        [Test, Timeout(60_000)]
        public void EveryFieldIsReadByTheCode()
        {
            var sources = Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts", "View"), "*.cs", SearchOption.AllDirectories)
                .Where(p => Path.GetFileName(p) != "LayoutTuning.cs" && !p.Contains("LayoutTuningInspector")).Select(File.ReadAllText).ToList();
            var unread = new List<string>();
            tuning = ScriptableObject.CreateInstance<LayoutTuning>();
            foreach (var e in Entries(tuning, null).GroupBy(e => e.Name.Split('[')[0]).Select(g => g.First()))
            {
                string field = e.Field.Name;
                var read = new Regex(@"\." + Regex.Escape(field) + @"\b");
                if (!sources.Any(s => read.IsMatch(s))) unread.Add(e.Name);
            }
            Assert.IsEmpty(unread, "fields no View code reads: " + string.Join(", ", unread));
        }

        // ---- fingerprints -----------------------------------------------------------------------------------------------------------------------------

        private static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (; t != null && t != root; t = t.parent) parts.Add(t.name + "#" + t.GetSiblingIndex());
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static Dictionary<string, string> Pure(int w, int h)
        {
            var rects = new SortedDictionary<string, Rect>(StringComparer.Ordinal);
            LayoutSnapshotTests.CapturePure(w, h, rects);
            return rects.ToDictionary(p => "R " + p.Key, p => p.Value.ToString("F2"));
        }

        private static Dictionary<string, string> Built(string screen, int w, int h, bool compact)
        {
            var result = new Dictionary<string, string>();
            var open = OpenOf(screen);
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                foreach (var pair in OneLayoutTests.Collect(screens, open)) result["R " + pair.Key] = pair.Value.ToString("F2");
                foreach (var text in screens.Screen.GetComponentsInChildren<TextMeshProUGUI>(false))
                    result["T " + PathOf(text.transform, screens.Screen)] = text.fontSize.ToString("0.##") + (text.enableAutoSizing ? "a" : "");
                foreach (var graphic in screens.Screen.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))   // (the part of a tap target no rect shows)
                    if (graphic.raycastTarget) result["P " + PathOf(graphic.transform, screens.Screen)] = graphic.raycastPadding.ToString("F2");
            }
            return result;
        }

        // One screen on one shape: the defaults captured twice (a key that differs between the two is noise, never a change), and the screen built with a
        // given set of fields changed.
        private sealed class Config
        {
            public string Screen; public int W, H; public bool Compact;
            public Dictionary<string, string> Baseline; public HashSet<string> Noise;
            public string Label => $"{Screen} {W}x{H} {(Compact ? "touch" : "mouse")}";
        }

        private Config MakeConfig(string screen, int w, int h, bool compact)
        {
            LayoutTuning.Override = null;
            var a = Built(screen, w, h, compact);
            var b = Built(screen, w, h, compact);
            var noise = new HashSet<string>();
            foreach (var k in a.Keys.Union(b.Keys)) if (!a.TryGetValue(k, out var x) || !b.TryGetValue(k, out var y) || x != y) noise.Add(k);
            return new Config { Screen = screen, W = w, H = h, Compact = compact, Baseline = a, Noise = noise };
        }

        private static string FirstChange(Dictionary<string, string> baseline, HashSet<string> noise, Dictionary<string, string> now)
        {
            foreach (var k in baseline.Keys.Union(now.Keys))
            {
                if (noise.Contains(k) || k.Contains("DeckListContent#")) continue;   // (the deck list is a pool bound to whatever the run saved)
                if (!baseline.TryGetValue(k, out var x) || !now.TryGetValue(k, out var y) || x != y)
                    return (k[0] == 'T' ? "text size " : k[0] == 'P' ? "tap padding " : "rect ") + k.Substring(2);
            }
            return null;
        }

        // ---- the fields -------------------------------------------------------------------------------------------------------------------------------

        // Behaviour no rect shows: a probe reads it straight from the code that uses the value.
        private static readonly Dictionary<string, Func<string>> Probes = new Dictionary<string, Func<string>>
        {
            ["touch.dragMillimetres"] = () => TouchSlop.Millimetres.ToString("0.###"),
            ["touch.longPressSeconds"] = ProbeLongPress,
            ["settings.barVisual"] = ProbeScrollbarThumb,   // (the bar hides itself when the page fits: its width is read even then)
            ["settings.barGrab"] = ProbeScrollbarGutter,    // (the rows give the bar its gutter only when a page scrolls: the bar's own place is read)
            ["settings.barMargin"] = ProbeScrollbarGutter,
            ["touch.minTap"] = ProbeTapAreas,               // (a tap area is raycast padding, not a rect)
        };

        private static string ProbeScrollbarGutter()
        {
            using (var screens = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                new SettingsScreen(screens.Screen, 3, () => { });
                var bar = screens.Screen.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Scrollbar");
                return $"{bar.offsetMin.x:0.###} {bar.offsetMax.x:0.###}";
            }
        }

        private static string ProbeTapAreas()
        {
            var layout = BoardLayout.OneVsOne(980, 720);
            return $"{layout.ChipTapHeight:0.###} {layout.FieldTapWidth:0.###}";
        }

        private static string ProbeScrollbarThumb()
        {
            using (var screens = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                new SettingsScreen(screens.Screen, 3, () => { });
                var track = screens.Screen.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Track" && r.parent.name == "Scrollbar");
                return track.sizeDelta.x.ToString("0.###");
            }
        }

        private static string ProbeLongPress()
        {
            var field = typeof(PromptView).GetField("longPressPeek", BindingFlags.NonPublic | BindingFlags.Instance);
            if (field == null) return "no field";
            using (var screens = new ScreenCoverageTests.Screens(1280, 720, false, true))
                return ((float)field.GetValue(screens.Prompts())).ToString("0.###");
        }

        private static IEnumerable<Entry> Entries(LayoutTuning t, string only)
        {
            foreach (var groupField in typeof(LayoutTuning).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var group = groupField.GetValue(t);
                if (group == null || !groupField.FieldType.IsDefined(typeof(SerializableAttribute), false)) continue;
                if (only != null && groupField.Name != only) continue;
                foreach (var field in groupField.FieldType.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    var range = field.GetCustomAttribute<UnityEngine.RangeAttribute>();
                    bool array = field.FieldType == typeof(float[]);
                    if (!array && field.FieldType != typeof(float) && field.FieldType != typeof(int)) continue;
                    int length = array ? ((float[])field.GetValue(group)).Length : 1;
                    for (int i = 0; i < length; i++)
                    {
                        int index = array ? i : -1;
                        float current = array ? ((float[])field.GetValue(group))[i] : Convert.ToSingle(field.GetValue(group));
                        yield return new Entry
                        {
                            Name = $"{groupField.Name}.{field.Name}" + (array ? $"[{i}]" : ""), Group = group, Field = field, Index = index, Current = current,
                            Min = range != null ? range.min : current * 0.5f, Max = range != null ? range.max : current * 2f, Integer = field.FieldType == typeof(int),
                        };
                    }
                }
            }
        }

        private void CheckClock(string group, List<Entry> open)
        {
            if (clock.Elapsed.TotalSeconds > LimitSeconds)
            {
                Write(group, open, "TIME LIMIT");
                Assert.Fail($"{group}: over {LimitSeconds} s with {open.Count} fields unproven ({string.Join(", ", open.Select(e => e.Name))}): redesign before running more");
            }
        }

        private void Write(string group, List<Entry> all, string note)
        {
            File.AppendAllText(reportPath, $"## {group} ({clock.Elapsed.TotalSeconds:0.0} s) {note}\n" + string.Join("\n", all.Select(e => $"{e.Name}\t{e.Proof ?? "DEAD"}")) + "\n");
        }

        private bool Changed(Config c, IEnumerable<Entry> set, int variant, out string hit)
        {
            hit = null;
            var applied = new List<Entry>();
            foreach (var e in set) { float? v = e.Variant(variant); if (v.HasValue) { e.Set(v.Value); applied.Add(e); } }
            if (applied.Count == 0) return false;
            LayoutTuning.Override = tuning;
            Dictionary<string, string> now;
            try { now = Built(c.Screen, c.W, c.H, c.Compact); }
            finally { LayoutTuning.Override = null; foreach (var e in applied) e.Restore(); }
            hit = FirstChange(c.Baseline, c.Noise, now);
            return hit != null;
        }

        // Group testing: proves each field of `set` that moves something on this screen, in about log2(n) builds per field that does.
        private void Resolve(Config c, List<Entry> set, int variant, string group, List<Entry> all)
        {
            CheckClock(group, all.Where(e => e.Proof == null).ToList());
            if (set.Count == 0 || !Changed(c, set, variant, out string hit)) return;
            if (set.Count == 1) { set[0].Proof = $"{hit} on {c.Label} (variant {variant})"; return; }
            var left = set.Take(set.Count / 2).ToList();
            var right = set.Skip(set.Count / 2).ToList();
            Resolve(c, left, variant, group, all);
            Resolve(c, right, variant, group, all);
        }

        [TestCase("lobby"), TestCase("deckBuilder"), TestCase("board"), TestCase("hand"), TestCase("leftColumn"), TestCase("topBar"), TestCase("prompts")]
        [TestCase("desktop"), TestCase("menus"), TestCase("mainMenu"), TestCase("play"), TestCase("settings"), TestCase("text"), TestCase("touch")]
        [Explicit("slow: builds screens; one case per group, each limited to " + "110 s")]
        [Timeout(180_000)]
        public void EveryFieldMovesSomething(string group)
        {
            reportPath = Path.Combine(Path.GetTempPath(), "layout-wiring-report.txt");
            clock.Restart();
            tuning = ScriptableObject.CreateInstance<LayoutTuning>();
            // The left column's small-form viewer fields (art share, top, stat height, icon) only act when the viewer cannot take the wide form: prove them there.
            if (group == "leftColumn") tuning.touch.viewerMinLines = tuning.desktop.viewerMinLines = 99;
            var all = Entries(tuning, group).ToList();
            var open = all.Where(e => e.Proof == null).ToList();
            bool touch = group == "touch" || group == "leftColumn";   // (the left column numbers are the touch ones: the desktop has its own, see "desktop")

            // 1. probes
            foreach (var e in all.Where(e => Probes.ContainsKey(e.Name)).ToList())
            {
                LayoutTuning.Override = null;
                string before = Probes[e.Name]();
                for (int v = 0; v < 4 && e.Proof == null; v++)
                {
                    float? value = e.Variant(v);
                    if (!value.HasValue) continue;
                    e.Set(value.Value); LayoutTuning.Override = tuning;
                    string after = Probes[e.Name]();
                    LayoutTuning.Override = null; e.Restore();
                    if (after != before) e.Proof = $"probe {before} -> {after}";
                }
            }

            // 2. pure layouts, field by field
            if (PureGroups.Contains(group))
            {
                var pureShapes = new[] { (1920, 1080), (1280, 720), (2400, 1080), (1024, 768), (1080, 1920), (720, 1280) };
                var baseline = pureShapes.ToDictionary(s => s, s => Pure(s.Item1, s.Item2));
                foreach (var e in all.Where(e => e.Proof == null))
                {
                    for (int v = 0; v < 4 && e.Proof == null; v++)
                    {
                        float? value = e.Variant(v);
                        if (!value.HasValue) continue;
                        e.Set(value.Value); LayoutTuning.Override = tuning;
                        foreach (var s in pureShapes)
                        {
                            string hit = FirstChange(baseline[s], new HashSet<string>(), Pure(s.Item1, s.Item2));
                            if (hit != null) { e.Proof = $"pure {hit} at {s.Item1}x{s.Item2}"; break; }
                        }
                        LayoutTuning.Override = null; e.Restore();
                    }
                }
            }

            // 3. built screens, batched
            var shapes = new[] { (Shapes[0].w, Shapes[0].h), (Shapes[1].w, Shapes[1].h) };
            var modes = group == "prompts" || group == "leftColumn" ? new[] { false, true } : new[] { touch };   // (the prompts have fields of both kinds: a mouse bar and a touch bar; the left column's are the desktop's and, for the small viewer, the phone's)
            foreach (var screen in Home[group])
                foreach (var shape in shapes)
                    foreach (bool mode in modes)
                    {
                        open = all.Where(e => e.Proof == null).ToList();
                        if (open.Count == 0) break;
                        CheckClock(group, open);
                        var config = MakeConfig(screen, shape.Item1, shape.Item2, mode);
                        for (int v = 0; v < 4; v++) Resolve(config, all.Where(e => e.Proof == null).ToList(), v, group, all);
                    }

            // 4. whatever a batch missed (changes that cancelled each other): alone, on every screen of the group
            foreach (var e in all.Where(e => e.Proof == null && !Probes.ContainsKey(e.Name)).ToList())
                foreach (var screen in Home[group])
                {
                    if (e.Proof != null) break;
                    var config = MakeConfig(screen, 1920, 1080, touch);
                    for (int v = 0; v < 4 && e.Proof == null; v++) Resolve(config, new List<Entry> { e }, v, group, all);
                }

            Write(group, all, "done");
            var dead = all.Where(e => e.Proof == null).Select(e => e.Name).ToList();
            Assert.IsEmpty(dead, $"{group}: {dead.Count} of {all.Count} fields move nothing ({clock.Elapsed.TotalSeconds:0.0} s): " + string.Join(", ", dead));
        }
    }
}
