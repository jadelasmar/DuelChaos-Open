using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.Engine.Tests
{
    // Guard: no stray .md / .txt file may appear. New information goes into the file that owns it
    // (see "Documentation map" in CLAUDE.md). To allow a new doc, add it to Allowed and to that map.
    public class DocsTests
    {
        private static readonly string[] Allowed =
        {
            "CLAUDE.md", "README.md", "Credits.md",
            "Docs/rules.md", "Docs/making-cards.md", "Docs/project-status.md",
            "Assets/Art/UI/README.md",
        };

        // Folders whose .md / .txt files are not ours (licences, generated or third-party text).
        private static readonly string[] IgnoredFolders = { "Assets/Fonts/", "Assets/TextMesh Pro/" };

        // The doc files (relative paths with '/') that are neither listed nor in a folder that may hold documents.
        public static System.Collections.Generic.List<string> Stray(System.Collections.Generic.IEnumerable<string> files) => files
            .Where(f => !IgnoredFolders.Any(f.StartsWith))
            .Where(f => !f.StartsWith("ProjectSettings/"))
            .Except(Allowed)
            .ToList();

        [Test]
        public void StrayDocFilesFailAndTheMutationIsSeen()
        {
            CollectionAssert.AreEqual(new[] { "Docs/notes.md" }, Stray(new[] { "Docs/notes.md", "README.md", "Assets/Fonts/OFL-Barlow.txt" }), "an unlisted file in Docs is stray");
            CollectionAssert.AreEqual(new[] { "Assets/Scripts/notes.md" }, Stray(new[] { "Assets/Scripts/notes.md" }));
        }

        // The paths named in the first column of the CLAUDE.md "Documentation map" (globs are skipped).
        public static System.Collections.Generic.List<string> MapPaths(string claudeMd)
        {
            var paths = new System.Collections.Generic.List<string>();
            bool inMap = false;
            foreach (var line in claudeMd.Split((char)10))
            {
                if (line.StartsWith("**Documentation map**")) { inMap = true; continue; }
                if (!inMap) continue;
                if (line.StartsWith("**")) break;
                if (!line.StartsWith("| `")) continue;
                string firstColumn = line.Split('|')[1];
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(firstColumn, "`([^`]+)`"))
                    if (!m.Groups[1].Value.Contains("*")) paths.Add(m.Groups[1].Value);
            }
            return paths;
        }

        [Test]
        public void MapPathsReadsTheFirstColumnAndSkipsGlobs()
        {
            const string md = @"x
**Documentation map** (note)
| File | Owns |
|---|---|
| `A.md` | `not/this.md` |
| `B.md`, `Dir/*.txt` | y |

**Next**
| `C.md` | z |
";
            CollectionAssert.AreEqual(new[] { "A.md", "B.md" }, MapPaths(md));
        }


        [Test]
        public void EveryPathInTheClaudeMdDocumentationMapExists()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var paths = MapPaths(File.ReadAllText(Path.Combine(root, "CLAUDE.md")));
            Assert.IsNotEmpty(paths, "the Documentation map was not found in CLAUDE.md");
            var missing = paths.Where(p => !File.Exists(Path.Combine(root, p)) && !Directory.Exists(Path.Combine(root, p))).ToList();
            Assert.IsEmpty(missing, "CLAUDE.md Documentation map names files that do not exist: " + string.Join(", ", missing));
        }
        [Test]
        public void OnlyListedDocFilesExist()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var found = Stray(new[] { "Assets", "Docs" }
                .SelectMany(d => Directory.GetFiles(Path.Combine(root, d), "*.*", SearchOption.AllDirectories))
                .Concat(Directory.GetFiles(root))
                .Where(f => f.EndsWith(".md") || f.EndsWith(".txt"))
                .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')));
            Assert.IsEmpty(found, "Unlisted doc files (put the text in the owning doc, see CLAUDE.md Documentation map): " + string.Join(", ", found));
        }

    }
}
