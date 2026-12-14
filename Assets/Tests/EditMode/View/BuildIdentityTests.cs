using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DuelChaos.View.Editor;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The build identity: a short hash of the game-logic sources (Engine and View, not Editor code, not tests). Two builds with the same cards.json but other
    // logic would desync in lockstep, so the LAN host refuses a client whose identity differs (LanHandshake). The value depends on the source text only.
    public class BuildIdentityTests
    {
        private static List<(string, string)> Set() => new List<(string, string)>
        {
            ("Scripts/View/A.cs", "class A {}\n"),
            ("Scripts/Engine/B.cs", "class B {}\r\n"),
        };

        [Test]
        public void TheSameFilesInAnyOrderGiveTheSameIdentity()
        {
            var forward = Set();
            Assert.AreEqual(BuildIdentity.Of(forward), BuildIdentity.Of(Enumerable.Reverse(forward)));
        }

        [Test]
        public void LineEndingsAndAByteOrderMarkDoNotChangeIdentity()
        {
            string unix = BuildIdentity.Of(new[] { ("Scripts/View/A.cs", "a\nb\nc\n") });
            Assert.AreEqual(unix, BuildIdentity.Of(new[] { ("Scripts/View/A.cs", "a\r\nb\r\nc\r\n") }), "a Windows checkout");
            Assert.AreEqual(unix, BuildIdentity.Of(new[] { ("Scripts/View/A.cs", "a\rb\rc\r") }), "an old Mac checkout");
            Assert.AreEqual(unix, BuildIdentity.Of(new[] { ("Scripts/View/A.cs", "﻿a\nb\nc\n") }), "a file saved with a byte order mark");
        }

        [Test]
        public void EveryKindOfChangeGivesItsOwnIdentity()
        {
            string baseline = BuildIdentity.Of(Set());
            var edited = Set(); edited[1] = (edited[1].Item1, "class B { int x; }\n");
            var renamed = Set(); renamed[1] = ("Scripts/Engine/C.cs", "class B {}\r\n");
            var extra = Set(); extra.Add(("Scripts/Engine/D.cs", ""));
            var fewer = Set(); fewer.RemoveAt(0);
            var moved = Set(); moved[0] = ("Scripts/Engine/A.cs", moved[0].Item2);   // the same text in another folder
            var all = new[] { edited, renamed, extra, fewer, moved }.Select(BuildIdentity.Of).ToList();
            CollectionAssert.DoesNotContain(all, baseline);
            Assert.AreEqual(all.Count, all.Distinct().Count(), "each change gives its own identity");
        }

        // The value was computed by a separate script (Python, SHA-256 of "path US text RS" per file, sorted by path) and not by this code: it proves that nothing
        // depends on the machine, and that Windows and Mac checkouts of one commit agree.
        [TestCase("en-US")]
        [TestCase("tr-TR")]
        [TestCase("de-DE")]
        [TestCase("ar-SA")]
        public void TheIdentityOfFixedFilesIsAKnownValueUnderAnyCulture(string culture)
        {
            var saved = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                Assert.AreEqual("4baad7aca83d034d", BuildIdentity.Of(Set()));
            }
            finally { CultureInfo.CurrentCulture = saved; }
        }

        [TestCase("Scripts/Engine/DuelEngine.cs", true)]
        [TestCase("Scripts/Engine/Effects/DrawEffect.cs", true)]
        [TestCase("Scripts/View/Net/NetSession.cs", true)]
        [TestCase("Scripts/View/Board/DuelController.cs", true)]
        [TestCase("Scripts/View/Editor/BuildMenu.cs", false)]
        [TestCase("Scripts/View/Editor/Sub/Tool.cs", false)]
        [TestCase("Tests/EditMode/View/BuildIdentityTests.cs", false)]
        [TestCase("Scripts/Engine/readme.txt", false)]
        [TestCase("Scripts/Other/Thing.cs", false)]
        [TestCase("Scripts/Engine/Editor.cs", true)]   // (a file called Editor.cs is not the Editor folder)
        public void OnlyTheEngineAndTheRuntimeViewSourcesCount(string path, bool counts)
        {
            Assert.AreEqual(counts, BuildIdentity.IsGameLogic(path));
        }

        [Test]
        public void IdentityOfAFolderChangesWithLogicFilesAndNotWithEditorCodeOrTests()
        {
            string root = Path.Combine(Path.GetTempPath(), "buildidentity-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                void Put(string path, string text)
                {
                    string full = Path.Combine(root, path);
                    Directory.CreateDirectory(Path.GetDirectoryName(full));
                    File.WriteAllText(full, text);
                }
                Put("Scripts/Engine/E.cs", "class E {}\n");
                Put("Scripts/View/V.cs", "class V {}\n");
                string baseline = BuildIdentity.FromSources(root);
                Assert.AreEqual(16, baseline.Length);

                Put("Scripts/View/Editor/M.cs", "class M {}\n");
                Put("Tests/T.cs", "class T {}\n");
                Put("Scripts/Engine/notes.txt", "x");
                Assert.AreEqual(baseline, BuildIdentity.FromSources(root), "Editor code, tests and non-code files are not game logic");

                Put("Scripts/Engine/E.cs", "class E { int x; }\n");
                string edited = BuildIdentity.FromSources(root);
                Assert.AreNotEqual(baseline, edited, "an engine change is a different build");

                Put("Scripts/Engine/E.cs", "class E { int x; }\r\n");
                Assert.AreEqual(edited, BuildIdentity.FromSources(root), "the same text with other line endings is the same build");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Test]
        public void TheEditorValueIsTheHashOfTheProjectsOwnSourcesAndHasTheShapeOfTheFingerprint()
        {
            string current = BuildIdentity.Current;
            Assert.AreEqual(16, current.Length);
            Assert.IsTrue(current.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')), current);
            Assert.AreEqual(current, BuildIdentity.FromSources(Application.dataPath));
            Assert.AreEqual(current, BuildIdentity.Current);
        }

        [Test]
        public void ABuildWithoutItsIdentityFileNeverMatchesAnyOtherBuild()
        {
            string a = BuildIdentity.Resolve(null), b = BuildIdentity.Resolve("");
            Assert.AreNotEqual(a, b, "two builds that lost their file must not join each other");
            Assert.AreNotEqual(a, BuildIdentity.Resolve("not a hash"));
            Assert.AreNotEqual(a, BuildIdentity.Current);
            Assert.AreEqual("0123456789abcdef", BuildIdentity.Resolve("0123456789abcdef\r\n"), "a good file, with the line end an editor adds");
        }

        [Test]
        public void TheBuildStepWritesTheSameIdentityTheEditorComputesAndNeedsNoDeveloperAction()
        {
            string path = BuildIdentityStep.Write();
            Assert.AreEqual(BuildIdentityStep.AssetPath, path);
            Assert.AreEqual(BuildIdentity.Current, File.ReadAllText(Path.Combine(Application.dataPath, "..", path)).Trim());
            Assert.IsInstanceOf<UnityEditor.Build.IPreprocessBuildWithReport>(new BuildIdentityStep.Hook(), "every Unity build runs the step by itself");
        }
    }
}
