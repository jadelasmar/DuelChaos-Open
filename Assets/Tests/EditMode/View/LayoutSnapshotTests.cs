using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The rectangle of every visible object of every screen, and every number of the pure layouts, on the five shapes of the resolution matrix, compared with
    // a stored snapshot (Snapshots/LayoutRects.txt.gz). A change to the layout code that moves anything shows up here; Explicit WriteSnapshot makes the file
    // again (only after a layout change Jad wants). The asset LayoutTuning at its defaults must reproduce it.
    public class LayoutSnapshotTests
    {
        private const float Tolerance = 0.01f;
        private static string SnapshotPath => Path.Combine(Application.dataPath, "Tests/EditMode/View/Snapshots/LayoutRects.txt.gz");

        // Objects whose rect depends on something other than the layout (what a list is bound to).
        private static readonly string[] Excluded = { "ActionMenu#", "DeckListContent#", "Decor" };   // Decor*: ornaments (sleeves, shadows, glows), not layout

        private static readonly (string name, int w, int h)[] PureShapes =
            BoardLayoutFitTests.Shapes.Concat(new[] { ("390x844", 390, 844) }).ToArray();

        public static IEnumerable<string> CaseNames()
        {
            foreach (var (name, _) in ScreenCoverageTests.All)
                foreach (var shape in BoardLayoutFitTests.Shapes) yield return $"{name}_{shape.name}";
            foreach (var shape in PureShapes) yield return $"PureLayouts_{shape.name}";
        }

        public static IEnumerable<TestCaseData> Cases() =>
            CaseNames().Select(n => new TestCaseData(n).SetName(n));

        // case name -> path -> rect. Whole-screen cases build a real screen; the pure case calls the layout functions.
        internal static SortedDictionary<string, Rect> Capture(string caseName)
        {
            int cut = caseName.LastIndexOf('_');
            string name = caseName.Substring(0, cut), shapeName = caseName.Substring(cut + 1);
            var shape = PureShapes.First(s => s.name == shapeName);
            var result = new SortedDictionary<string, Rect>(StringComparer.Ordinal);
            if (name == "PureLayouts") { CapturePure(shape.w, shape.h, result); return result; }
            var open = ScreenCoverageTests.All.First(a => a.name == name).open;
            Dictionary<string, Rect> rects;
            using (var screens = new ScreenCoverageTests.Screens(shape.w, shape.h, false, false)) rects = OneLayoutTests.Collect(screens, open);
            foreach (var pair in rects)
                if (!Excluded.Any(n => pair.Key.Contains(n))) result[pair.Key] = pair.Value;
            return result;
        }

        internal static void CapturePure(int w, int h, SortedDictionary<string, Rect> into)
        {
            foreach (bool compact in new[] { false, true })
            {
                var metrics = ScreenMetrics.Of(w, h, new Rect(0, 0, w, h), compact);
                float width = metrics.FullWidth - HudView.LeftWidthFor(compact);
                string c = compact ? "Compact" : "Desktop";
                Dump($"Board1v1_{c}", BoardLayout.OneVsOne(width, metrics.Height), into, 0);
                Dump($"Board2v2_{c}", BoardLayout.TwoVsTwo(width, metrics.Height), into, 0);
            }
            foreach (int dev in new[] { 0, 4 })
                foreach (float minText in new float[] { 0, 18 })
                    Dump($"Start_dev{dev}_min{minText}", StartScreenLayout.Make(w, h, 4, dev, (word, size) => word.Length * size * 0.55f, minText), into, 0);
            foreach (bool notice in new[] { false, true })
                Dump($"DeckBuilder_notice{notice}", DeckBuilderLayout.Make(w, h, notice), into, 0);
        }

        // Every public field of a layout object: numbers, rects, points, and the arrays and lists of those. Properties are derived, so they are left out.
        internal static void Dump(string key, object value, SortedDictionary<string, Rect> into, int depth)
        {
            if (value == null || depth > 6) return;
            switch (value)
            {
                case float f: into[key] = new Rect(f, 0, 0, 0); return;
                case int i: into[key] = new Rect(i, 0, 0, 0); return;
                case Rect r: into[key] = r; return;
                case Vector2 v: into[key] = new Rect(v.x, v.y, 0, 0); return;
                case bool b: into[key] = new Rect(b ? 1 : 0, 0, 0, 0); return;
                case string _: return;
                case IEnumerable list:
                {
                    int index = 0;
                    foreach (var item in list) Dump($"{key}[{index++}]", item, into, depth + 1);
                    return;
                }
            }
            var type = value.GetType();
            if (type.Namespace != "DuelChaos.View") return;
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                Dump($"{key}.{field.Name}", field.GetValue(value), into, depth + 1);
        }

        private static string Line(string path, Rect r) =>
            string.Format(CultureInfo.InvariantCulture, "{0}\t{1:0.###}\t{2:0.###}\t{3:0.###}\t{4:0.###}", path, r.x, r.y, r.width, r.height);

        private static Dictionary<string, Dictionary<string, Rect>> loaded;

        internal static Dictionary<string, Dictionary<string, Rect>> Golden()
        {
            if (loaded != null) return loaded;
            Assert.IsTrue(File.Exists(SnapshotPath), "Snapshots/LayoutRects.txt.gz is missing: run the Explicit test WriteSnapshot on the code that is meant to be the reference");
            loaded = new Dictionary<string, Dictionary<string, Rect>>();
            using (var stream = new GZipStream(File.OpenRead(SnapshotPath), CompressionMode.Decompress))
            using (var reader = new StreamReader(stream))
            {
                Dictionary<string, Rect> current = null;
                for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
                {
                    if (line.StartsWith("## ", StringComparison.Ordinal)) { loaded[line.Substring(3)] = current = new Dictionary<string, Rect>(); continue; }
                    var p = line.Split('\t');
                    current[p[0]] = new Rect(float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture),
                                             float.Parse(p[3], CultureInfo.InvariantCulture), float.Parse(p[4], CultureInfo.InvariantCulture));
                }
            }
            return loaded;
        }

        // The largest difference of any number of the two sets, and the differences that are over the tolerance.
        // allowNew: a pure layout may gain fields (copies of tuning values) without moving anything; a screen gaining an object is a layout change.
        internal static float Compare(IDictionary<string, Rect> reference, IDictionary<string, Rect> now, List<string> problems, bool allowNew = false)
        {
            float max = 0;
            foreach (var pair in reference)
            {
                if (!now.TryGetValue(pair.Key, out var other)) { problems.Add($"{pair.Key} is gone"); continue; }
                float d = Mathf.Max(Mathf.Abs(pair.Value.x - other.x), Mathf.Abs(pair.Value.y - other.y), Mathf.Abs(pair.Value.width - other.width), Mathf.Abs(pair.Value.height - other.height));
                max = Mathf.Max(max, d);
                if (d > Tolerance) problems.Add($"{pair.Key}: {pair.Value} -> {other}");
            }
            if (!allowNew) foreach (var key in now.Keys) if (!reference.ContainsKey(key)) problems.Add($"{key} is new");
            return max;
        }

        public static float MaxDelta;   // of the last case compared, for the report

        [TestCaseSource(nameof(Cases))]
        public void EveryRectIsTheSnapshot(string caseName)
        {
            Assert.IsTrue(Golden().TryGetValue(caseName, out var reference), $"{caseName} is not in the snapshot");
            var problems = new List<string>();
            MaxDelta = Compare(reference, Capture(caseName), problems, allowNew: caseName.StartsWith("PureLayouts", StringComparison.Ordinal));
            Assert.IsEmpty(problems, $"{problems.Count} differences (max {MaxDelta}): " + string.Join(" | ", problems.Take(6)));
        }

        [Test, Explicit("Writes Snapshots/LayoutRects.txt.gz from the code as it is now")]
        public void WriteSnapshot()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SnapshotPath));
            var text = new StringBuilder();
            foreach (var name in CaseNames())
            {
                text.Append("## ").Append(name).Append('\n');
                foreach (var pair in Capture(name)) text.Append(Line(pair.Key, pair.Value)).Append('\n');
            }
            using (var stream = new GZipStream(File.Create(SnapshotPath), System.IO.Compression.CompressionLevel.Optimal))
            {
                var bytes = new UTF8Encoding(false).GetBytes(text.ToString());
                stream.Write(bytes, 0, bytes.Length);
            }
            loaded = null;
            TestContext.WriteLine($"Wrote {new FileInfo(SnapshotPath).Length} bytes, {text.Length} chars of text");
        }

        // The snapshot code is deterministic: the same code gives the same numbers twice (otherwise the snapshot would be noise).
        [Test, Explicit("Captures every case twice and compares")]
        public void CapturingTwiceGivesTheSameNumbers()
        {
            var unstable = new List<string>();
            foreach (var name in CaseNames())
            {
                var problems = new List<string>();
                Compare(Capture(name), Capture(name), problems);
                if (problems.Count > 0) unstable.Add($"{name}: {problems.Count} e.g. {problems[0]}");
            }
            Assert.IsEmpty(unstable, string.Join("\n", unstable.Take(20)));
        }
    }
}
