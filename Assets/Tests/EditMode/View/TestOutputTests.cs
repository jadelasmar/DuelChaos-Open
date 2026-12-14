using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // A test run must leave the working tree as it found it. A test that writes into the repository's Docs folder (the screenshot makers) is a
    // generator, not a check: it is [Explicit], so only a person who asks for it rewrites tracked files. Tests that write in a temp folder are free; the one build file a test writes (Assets/Resources/BuildIdentity.bytes) is in .gitignore.
    public class TestOutputTests
    {
        private static readonly Regex Writes = new Regex(@"File\.(WriteAll|Create|Copy|Move)|new StreamWriter|CreateAsset|SaveAsPng|EncodeToPNG");
        private static readonly Regex Aims = new Regex(@"""\.\./Docs");
        private static readonly Regex TestAttribute = new Regex(@"\[(Test|UnityTest|TestCase|TestCaseSource)\b");

        [Test]
        public void EveryTestFileThatWritesIntoDocsMarksAllItsTestsExplicit()
        {
            var offenders = new System.Collections.Generic.List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Tests"), "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file) == "TestOutputTests.cs") continue;
                string text = File.ReadAllText(file);
                if (!Writes.IsMatch(text) || !Aims.IsMatch(text)) continue;
                int tests = TestAttribute.Matches(text).Count, explicitTests = Regex.Matches(text, @"Explicit\(").Count;
                if (explicitTests < tests) offenders.Add($"{Path.GetFileName(file)}: {tests} tests, {explicitTests} Explicit");
            }
            Assert.IsEmpty(offenders, "these files write into the repository on every run: " + string.Join("; ", offenders));
        }
    }
}
