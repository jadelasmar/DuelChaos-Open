using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The main menu's layout maths over the five wide screen shapes of CLAUDE.md and the two portrait phones (390 x 844 and
    // 360 x 640), with and without a notch, and the entry model. Pure functions: no scene, only the font to measure the wordmark.
    public class StartScreenLayoutTests
    {
        private const int Main = 5, Dev = 4;   // Quit on Windows + the four dev entries: the tallest menu

        public static readonly (string name, int w, int h)[] AllShapes =
            BoardLayoutFitTests.Shapes.Concat(new[] { ("390x844", 390, 844), ("360x640", 360, 640) }).ToArray();

        private UiTheme previousTheme;
        private GameObject measurer;
        private TextMeshProUGUI measure;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            Assert.IsNotNull(Ui.Theme, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
            measurer = new GameObject("Measure", typeof(RectTransform));
            measure = measurer.AddComponent<TextMeshProUGUI>();
            measure.font = Ui.Theme.displayFont;
            measure.textWrappingMode = TextWrappingModes.NoWrap;
        }

        [TearDown]
        public void TearDown()
        {
            Ui.Theme = previousTheme;
            Object.DestroyImmediate(measurer);
        }

        private float Width(string word, float size)
        {
            measure.fontSize = size;
            return measure.GetPreferredValues(word).x;
        }

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var shape in AllShapes)
                foreach (bool notch in new[] { false, true })
                    yield return new TestCaseData(shape.w, shape.h, notch).SetName($"{shape.name}_{(notch ? "Notch" : "NoNotch")}");
        }

        private StartScreenLayout Make(int w, int h, bool notch, int main, int dev, out ScreenMetrics metrics)
        {
            metrics = ScreenMetrics.Of(w, h, notch ? HudRig.NotchOf(w, h) : new Rect(0, 0, w, h), w < h);
            return StartScreenLayout.Make(metrics.SafeWidth, metrics.SafeHeight, main, dev, Width);
        }

        private static IEnumerable<(string name, Rect rect)> Named(StartScreenLayout l)
        {
            yield return ("Duel", l.First); yield return ("Mark", l.Mark); yield return ("Chaos", l.Second); yield return ("Tagline", l.Tagline);
            yield return ("Footer", l.Footer); yield return ("FooterText", l.FooterText); yield return ("Table", l.Table);
            if (l.DevLabel.width > 0) yield return ("DevLabel", l.DevLabel);
            for (int i = 0; i < l.Entries.Length; i++) yield return ("Entry" + i, l.Entries[i]);
        }

        [TestCaseSource(nameof(Cases))]
        public void EveryRectLiesInsideTheSafeArea(int w, int h, bool notch)
        {
            var l = Make(w, h, notch, Main, Dev, out var m);
            var area = new Rect(0, 0, m.SafeWidth, m.SafeHeight);
            var outside = Named(l).Where(n => n.rect.xMin < -0.5f || n.rect.yMin < -0.5f || n.rect.xMax > area.xMax + 0.5f || n.rect.yMax > area.yMax + 0.5f)
                                  .Select(n => $"{n.name} {n.rect} outside {area}").ToList();
            Assert.IsEmpty(outside, string.Join("\n", outside));
        }

        [TestCaseSource(nameof(Cases))]
        public void NothingOverlapsTheEntriesOrTheFooter(int w, int h, bool notch)
        {
            var l = Make(w, h, notch, Main, Dev, out _);
            var problems = new List<string>();
            for (int i = 0; i < l.Entries.Length; i++)
            {
                foreach (var (name, rect) in Named(l).Where(n => n.name != "Table" && !n.name.StartsWith("Entry") && n.name != "Mark"))
                    if (l.Entries[i].Overlaps(rect)) problems.Add($"entry {i} overlaps {name}");
                for (int j = i + 1; j < l.Entries.Length; j++)
                    if (l.Entries[i].Overlaps(l.Entries[j])) problems.Add($"entries {i} and {j} overlap");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [TestCaseSource(nameof(Cases))]
        public void TheWordmarkWithItsMarkFitsItsColumn(int w, int h, bool notch)
        {
            var l = Make(w, h, notch, Main, Dev, out var m);
            float text = Width(StartScreenLayout.FirstWord, l.WordmarkSize) + Width(StartScreenLayout.SecondWord, l.WordmarkSize);
            Assert.GreaterOrEqual(l.WordmarkSize, 22, "never below 22");
            Assert.LessOrEqual(l.Wordmark.xMax, m.SafeWidth + 0.5f);
            Assert.LessOrEqual(text + l.Mark.width, l.Wordmark.width + 1f);
            Assert.LessOrEqual(l.First.xMax, l.Mark.xMin + 0.5f);
            Assert.LessOrEqual(l.Mark.xMax, l.Second.xMin + 0.5f);
        }

        // The spec: entries 470 x 64 dp with a 12 gap on a wide screen, 342 x 84 on a phone (390 wide). The column grows as one page when the screen has room
        // (K >= the shape's own units per dp, never smaller), so the sizes are the design sizes times K; 48 dp is the least an entry may shrink to.
        [TestCase(1280, 720, 470f, 64f, 12f)]
        [TestCase(1920, 1080, 470f, 64f, 12f)]
        [TestCase(390, 844, 342f, 84f, 12f)]
        public void TheEntriesHaveTheDesignSizeTimesTheColumnScaleWhenThereIsRoom(int w, int h, float width, float height, float gap)
        {
            var l = StartScreenLayout.Make(w, h, Main, 0, Width);
            Assert.GreaterOrEqual(l.K, BaseK(w, h) - 0.001f, "the column grows, it never shrinks below the shape's own scale");
            for (int i = 0; i < Main; i++)
            {
                Assert.AreEqual(width * l.K, l.Entries[i].width, 0.6f, "entry " + i + " width");
                Assert.AreEqual(height * l.K, l.Entries[i].height, 0.6f, "entry " + i + " height");
                if (i > 0) Assert.AreEqual(gap * l.K, l.Entries[i].yMin - l.Entries[i - 1].yMax, 0.6f, "gap above entry " + i);
            }
        }

        // The layout's own scale for a safe area: canvas units per dp before the column grows.
        private static float BaseK(float w, float h) => w < h ? w / StartScreenLayout.PortraitW : Mathf.Min(w / StartScreenLayout.WideW, h / StartScreenLayout.WideH);

        [TestCaseSource(nameof(Cases))]
        public void EntriesStayBigEnoughToTapInAnyShapeAndDevEntriesAreSlim(int w, int h, bool notch)
        {
            var l = Make(w, h, notch, Main, Dev, out var m);
            for (int i = 0; i < Main; i++)
                Assert.GreaterOrEqual(l.Entries[i].height, StartScreenLayout.MinEntryHeight * l.K - 0.5f, "entry " + i + " height");
            for (int i = Main; i < Main + Dev; i++)
                Assert.GreaterOrEqual(l.Entries[i].height, 40 * l.K - 0.5f, "dev entry " + (i - Main));
            float baseK = BaseK(m.SafeWidth, m.SafeHeight);
            Assert.GreaterOrEqual(l.DescriptionSize, 13 * baseK - 0.01f, "text of at least 13 dp");
            Assert.GreaterOrEqual(l.FooterSize, 16 * baseK - 0.01f);
        }

        [TestCaseSource(nameof(Cases))]
        public void TheFooterIs44DpOnAWideScreenAnd56OnAPhone(int w, int h, bool notch)
        {
            var l = Make(w, h, notch, Main, Dev, out var m);
            Assert.AreEqual((w < h ? 56 : 44) * BaseK(m.SafeWidth, m.SafeHeight), l.Footer.height, 0.01f, "the footer does not grow with the column");
            Assert.AreEqual(m.SafeHeight, l.Footer.yMax, 0.01f, "at the bottom");
            Assert.AreEqual(m.SafeWidth, l.Footer.width, 0.01f, "full width");
        }

        [Test]
        public void APortraitPhoneCentresTheLogoAndAWideScreenKeepsItTopLeft()
        {
            var portrait = StartScreenLayout.Make(390, 844, Main, 0, Width);
            var pm = (SafeWidth: 390f, SafeHeight: 844f);
            Assert.IsTrue(portrait.Portrait);
            Assert.AreEqual(pm.SafeWidth / 2, portrait.Wordmark.center.x, 1f, "centred");
            Assert.AreEqual(pm.SafeWidth / 2, portrait.Entries[0].center.x, 1f, "the entries are centred too");
            var wide = StartScreenLayout.Make(1280, 720, Main, 0, Width);
            Assert.IsFalse(wide.Portrait);
            Assert.LessOrEqual(wide.Wordmark.xMin, 40.5f, "top-left");
            Assert.LessOrEqual(wide.Wordmark.yMin, 40, "top-left");
        }

        [Test]
        public void TheTableIsTheBoardArtRightOfTheEntriesNeverBehindThem()
        {
            foreach (var (w, h) in new[] { (390f, 844f), (1280f, 720f), (2400f, 1080f), (1920f, 1080f), (1920f, 1200f), (1024f, 768f) })
                foreach (int dev in new[] { 0, 5 })
                {
                    var l = StartScreenLayout.Make(w, h, Main, dev, Width);
                    if (l.Table.width <= 0) { Assert.IsTrue(l.Portrait || w / h < 1.4f, $"{w}x{h}: a wide screen has a table"); continue; }
                    Assert.LessOrEqual(l.Table.yMax, l.Footer.yMin + 0.5f, $"{w}x{h}: above the footer");
                    Assert.LessOrEqual(l.Table.xMax, w + 0.5f, $"{w}x{h}");
                    foreach (var entry in l.Entries) Assert.GreaterOrEqual(l.Table.xMin, entry.xMax, $"{w}x{h}: right of every entry");
                }
            Assert.Greater(StartScreenLayout.Make(1920, 1080, Main, 0, Width).Table.width, 0, "1920x1080 has a table");
            Assert.Greater(StartScreenLayout.Make(2400, 1080, Main, 0, Width).Table.width, 0, "2400x1080 has a table");
        }

        [Test]
        public void TheEntriesAreInTheSpecifiedOrderWithQuitOnWindowsOnly()
        {
            // (Trade after the deck builder, 2026-11-22)
            CollectionAssert.AreEqual(new[] { StartRows.Play, StartRows.Decks, StartRows.Replays, StartRows.Settings, StartRows.Quit, StartRows.Lab, StartRows.TagLab }, StartRows.For(false, true).Select(r => r.Id).ToArray());
            CollectionAssert.AreEqual(new[] { StartRows.Play, StartRows.Decks, StartRows.Replays, StartRows.Settings, StartRows.Lab, StartRows.TagLab }, StartRows.For(false, false).Select(r => r.Id).ToArray(), "no Quit off Windows and Android");
        }

        [Test]
        public void ADevBuildAddsTheTwoCardLabsUnderTheMainEntriesAndNoLocalDuel()
        {
            var dev = StartRows.For(true, true);
            CollectionAssert.AreEqual(new[] { StartRows.Play, StartRows.Decks, StartRows.Replays, StartRows.Settings, StartRows.Quit, StartRows.Lab, StartRows.TagLab }, dev.Select(r => r.Id).ToArray());
            Assert.IsTrue(dev.Skip(5).All(r => r.Small && r.Mode != null));
            Assert.AreEqual(DuelMode.Test, dev[5].Mode);
            Assert.AreEqual(DuelMode.TagTest, dev[6].Mode);
        }

        [Test]
        public void ReleaseHasTheCardLabToo()
        {
            // Jad (public copy): the Card Lab is in every build, so a player can try a new card.
            var release = StartRows.For(false, true);
            CollectionAssert.AreEqual(StartRows.For(true, true).Select(r => r.Id).ToArray(), release.Select(r => r.Id).ToArray());
            Assert.IsTrue(release.Where(r => r.Id == StartRows.Lab || r.Id == StartRows.TagLab).All(r => r.Small && r.Mode != null));
        }

        [Test]
        public void EveryMainEntryHasATitleADescriptionAndAnIcon()
        {
            var texts = new Dictionary<string, string>
            {
                [StartRows.Play] = "LAN or online with friends",
                [StartRows.Decks] = "Build, copy and share your decks", [StartRows.Replays] = "Watch your finished duels again", [StartRows.Settings] = "Sound, animation speed and other options", [StartRows.Quit] = "Close the game",
            };
            foreach (var row in StartRows.For(false, true).Where(r => !r.Small))
            {
                Assert.AreEqual(texts[row.Id], row.Description, row.Id);
                Assert.AreEqual(row.Title.ToUpperInvariant(), row.Title, "uppercase");
            }
            Assert.AreEqual("1v1 · 2v2", StartRows.For(false, true)[0].Tag);
        }

        [Test]
        public void TheMarkBetweenTheWordsIsAsWideAsItsShareOfTheWordmark()
        {
            var l = StartScreenLayout.Make(1280, 720, Main, 0, Width);
            Assert.AreEqual(l.WordmarkSize * StartScreenLayout.MarkWidth, l.Mark.width, 0.5f);
        }
    }
}
