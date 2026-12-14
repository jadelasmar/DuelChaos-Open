using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Scans of the game's own source (Category "ReleaseScan"), so a later change cannot open a way round the deck gate or put a development deck in a release build.
    [Category("ReleaseScan")]
    public class ReleaseScanTests
    {
        private static string[] Sources => Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories);

        private static string[] FilesWith(string text, string folder = "") =>
            Sources.Where(f => f.Replace(Path.DirectorySeparatorChar, '/').Contains(folder)).Where(f => File.ReadAllLines(f).Any(l => !l.TrimStart().StartsWith("//") && l.Contains(text)))
                   .Select(Path.GetFileName).OrderBy(n => n).ToArray();

        // The gate: a duel's engine is made in one place, DuelBuilder.MakeEngine, which refuses a deck that breaks the rules. (The engine's own file and the test
        // lab's empty decks are the only other places a DuelEngine is mentioned.)
        [Test]
        public void NoDuelEngineIsMadeInTheGameExceptByTheDuelBuilder()
        {
            var makers = FilesWith("new DuelEngine(", "Scripts/View");
            CollectionAssert.AreEqual(new[] { "DuelSetup.cs" }, makers, "every way into a duel ends in DuelBuilder.MakeEngine");
            Assert.AreEqual(4, File.ReadAllLines(Sources.First(f => f.EndsWith("DuelSetup.cs"))).Count(l => l.Contains("new DuelEngine(")), "the two test labs (empty), and the 1v1 and 2v2 duels (checked first)");
        }

        [Test]
        public void TheMinimumDeckSizeOfTheEngineIsOnlyRelaxedForTheTestLabs()
        {
            var lines = File.ReadAllLines(Sources.First(f => f.EndsWith("DuelSetup.cs")));
            Assert.AreEqual(2, lines.Count(l => l.Contains("DuelEngine.MinDeckSize")), "the 1v1 and the 2v2 duel keep the rule of 40; the labs have no decks at all");
            Assert.IsFalse(Sources.Any(f => File.ReadAllText(f).Contains("minDeckSize = test ? 0 : 1")), "the old relaxed minimum of 1 is gone");
        }

        // Stop 4b: the LAN carries card codes, checked by the host. A deck file path on the wire (or a deck chosen by path) would bring back the old whitelist.
        [Test]
        public void TheLanCodeNeverNamesADeckFile()
        {
            foreach (string word in new[] { "StarterDeckFiles", "DeckName(" })
                CollectionAssert.IsEmpty(FilesWith(word, "Scripts/View/Net"), "the LAN code uses " + word);
            CollectionAssert.IsEmpty(FilesWith("LobbySeat", "Scripts/View/Board"), "a lobby chair is not a duel setting");
        }

        [Test]
        public void NoLocalDuelIsLeftInTheMenuOrTheScreens()
        {
            foreach (string word in new[] { "Pass1v1", "Pass2v2", "DeckPickView", "StartScreen.DeckPick", "StartScreens.PickMode" })
                CollectionAssert.IsEmpty(FilesWith(word).Except(new[] { "DeckPickView.cs" }), "the code still has " + word);
        }

        // Stop 4c: the build identity is part of every join. A new call of Check or Hello without it would let two different builds join again.
        [Test]
        public void EveryJoinCheckAndEveryHelloCarriesTheBuildIdentity()
        {
            var lines = File.ReadAllLines(Sources.First(f => f.EndsWith("NetSession.cs"))).Where(l => !l.TrimStart().StartsWith("//")).ToArray();
            var checks = lines.Where(l => l.Contains("LanHandshake.Check(")).ToArray();
            var hellos = lines.Where(l => l.Contains("LanHandshake.Hello(")).ToArray();
            Assert.AreEqual(1, checks.Length, "the host checks a join in one place");
            Assert.AreEqual(1, hellos.Length, "a client says hello in one place");
            StringAssert.Contains("Build", checks[0]);
            StringAssert.Contains("Build", hellos[0]);
            CollectionAssert.IsEmpty(FilesWith("LanHandshake.Check(", "Scripts/View").Except(new[] { "NetSession.cs" }), "no other code decides who may join");
        }

        [Test]
        public void TheBuildIdentityIsComputedByTheBuildAndNotByHandAndNoNumberOfTheGameLogicIsKeptForIt()
        {
            string text = File.ReadAllText(Sources.First(f => f.EndsWith("BuildIdentity.cs")));
            StringAssert.Contains("SHA256", text);
            StringAssert.Contains("UNITY_EDITOR", text);
            Assert.IsTrue(Sources.Any(f => f.EndsWith("BuildIdentityStep.cs") && File.ReadAllText(f).Contains("IPreprocessBuildWithReport")), "every build writes the identity itself");
            CollectionAssert.IsEmpty(FilesWith("BuildNumber"), "no hand-kept number");
        }

        [Test]
        public void EveryLineTheHostReadsFromAClientIsBoundedByTheLimitsOfTheSession()
        {
            string text = File.ReadAllText(Sources.First(f => f.EndsWith("NetSession.cs")));
            foreach (string limit in new[] { "MaxClientLine", "MaxFirstLine", "MaxBytesPerPump", "MaxLinesPerSecond", "MaxPeers", "FirstLineSeconds" })
                StringAssert.Contains(limit, text, "the limit " + limit + " is part of how the host reads");
            Assert.IsFalse(text.Contains("peer.stream.Read(chunk, 0, chunk.Length)"), "the old read loop that took everything that had arrived");
        }

        // ---- unparked (Part 3) ----
        // The starter decks ship as data (Resources/StarterDecks) and are read in one place, BuiltInDecks; no code reads a deck list from a path,
        // and the CardLibrary carries no deck list.
        [Test]
        public void TheStarterDecksAreReadOnlyFromResourcesByBuiltInDecks()
        {
            foreach (string word in new[] { "BuiltDeckFiles", "TagDeckFiles", "TryFromPaths", "StarterDeckFiles", "Docs/decks", "modtest" })
                CollectionAssert.IsEmpty(FilesWith(word), "the game code uses " + word);
            CollectionAssert.AreEqual(new[] { "BuiltInDecks.cs" }, FilesWith("ResourceFolder).OrderBy"), "one reader of the starter deck files");
            Assert.IsFalse(File.ReadAllText(Sources.First(f => f.EndsWith("CardLibrary.cs"))).Contains("decks"), "the CardLibrary ships no deck list");
        }

        [Test]
        public void TheOnlyDeckFilesInTheRepositoryAreTheThreeStarterDecks()
        {
            Assert.IsFalse(Directory.Exists(Path.Combine(CardFactory.ProjectRoot, "Docs", "decks")), "no deck list folder");
            var files = Directory.GetFiles(Path.Combine(Application.dataPath, "Resources", BuiltInDecks.ResourceFolder), "*.json").Select(Path.GetFileName).OrderBy(n => n);
            CollectionAssert.AreEqual(new[] { "ground.json", "sky.json", "tide.json" }, files);
        }

    }
}
