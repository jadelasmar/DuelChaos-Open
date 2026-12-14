using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace DuelChaos.Engine.Tests
{
    // The block table of Docs/making-cards.md is generated from the engine source: every block of EffectRegistry and the EffectSpec settings its code reads.
    // The check fails when the table is stale; the Explicit WriteBlockTable writes it again (dotnet test --filter Name=WriteBlockTable).
    public class BlockTableTests
    {
        private const string Begin = "<!-- block-table:begin -->", End = "<!-- block-table:end -->";

        [Test]
        public void TheBlockTableInMakingCardsIsCurrent()
        {
            string doc = File.ReadAllText(DocPath());
            Assert.AreEqual(Render(), Between(doc), "Docs/making-cards.md has a stale block table: run the Explicit test WriteBlockTable.");
        }

        [Test]
        public void EveryBlockOfTheRegistryIsInTheTable()
        {
            var rows = Blocks().Select(b => b.name).ToList();
            CollectionAssert.IsNotEmpty(rows);
            foreach (string block in rows) Assert.IsTrue(EffectRegistry.IsBlock(block), block + " is in the table but the registry does not know it");
        }

        [Test, Explicit("Writes the block table of Docs/making-cards.md")]
        public void WriteBlockTable()
        {
            string path = DocPath(), doc = File.ReadAllText(path);
            int a = doc.IndexOf(Begin), b = doc.IndexOf(End);
            Assert.IsTrue(a >= 0 && b > a, "the markers are missing in Docs/making-cards.md");
            File.WriteAllText(path, doc.Substring(0, a + Begin.Length) + "\n" + Render() + doc.Substring(b));
        }

        // ---- generation ----

        internal static string Render()
        {
            var text = new StringBuilder();
            text.Append("Settings every block accepts: ").Append(string.Join(", ", Common().Select(f => "`" + f + "`"))).Append(".\n\n");
            text.Append("| Block | Kind | Its own settings |\n|---|---|---|\n");
            foreach (var (name, kind, fields) in Blocks())
                text.Append("| `").Append(name).Append("` | ").Append(kind).Append(" | ")
                    .Append(fields.Count == 0 ? "none" : string.Join(", ", fields.Select(f => "`" + f + "`"))).Append(" |\n");
            text.Append("\nTrigger words (`trigger`): ").Append(string.Join(", ", Words("Parse").Select(w => "`" + w + "`"))).Append(".\n\n");
            text.Append("Window words (`window`): ").Append(string.Join(", ", Words("ParseWindow").Select(w => "`" + w + "`"))).Append(".\n");
            text.Append("\n| Setting | Meaning |\n|---|---|\n");
            foreach (var (field, meaning) in Settings()) text.Append("| `").Append(field).Append("` | ").Append(meaning).Append(" |\n");
            return text.ToString();
        }

        // (block, "effect" or "trait", the settings its code reads apart from the common ones), sorted by name.
        internal static List<(string name, string kind, List<string> fields)> Blocks()
        {
            string registry = Source("Effects/EffectRegistry.cs");
            var common = new HashSet<string>(Common());
            var rows = new List<(string, string, List<string>)>();
            foreach (Match m in Regex.Matches(registry, "case \"(\\w+)\": return new (\\w+)\\((spec)?\\);"))
                rows.Add((m.Groups[1].Value, "effect", m.Groups[3].Success ? Fields(ClassSource(m.Groups[2].Value)).Except(common).ToList() : new List<string>()));
            foreach (Match m in Regex.Matches(registry, "\\[\"(\\w+)\"\\] = \\(card, spec\\) => \\{(.*?)\\},", RegexOptions.Multiline))
                rows.Add((m.Groups[1].Value, "trait", Fields(m.Groups[2].Value).Except(common).ToList()));
            return rows.OrderBy(r => r.Item1, System.StringComparer.Ordinal).ToList();
        }

        // The settings that the card builder and the registry read for every block (triggers, windows, costs).
        internal static List<string> Common()
        {
            string registry = Source("Effects/EffectRegistry.cs");
            int traits = registry.IndexOf("private static readonly Dictionary<string, Action<Card, EffectSpec>> Traits");
            int cases = registry.IndexOf("private static IEffect CreateBlock");
            string shared = registry.Substring(0, cases) + registry.Substring(registry.IndexOf("public static bool IsTrait", traits));
            return Fields(shared + Source("Cards/CardBuilder.cs")).Where(f => f != "block").ToList();
        }

        // The words a parse method of Triggers.cs knows, in source order.
        internal static List<string> Words(string method)
        {
            string source = Source("Triggers.cs");
            int start = source.IndexOf("static " + (method == "Parse" ? "TriggerEvent? Parse(" : "WindowKind? ParseWindow("));
            int end = source.IndexOf("\n        }", start);
            return Regex.Matches(source.Substring(start, end - start), "case \"(\\w+)\"").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
        }

        // Every EffectSpec field with its comment, the names of example cards left out.
        internal static List<(string field, string meaning)> Settings()
        {
            var list = new List<(string, string)>();
            foreach (Match m in Regex.Matches(Source("Effects/EffectSpec.cs"), "public \\w+ (\\w+);[ \\t]*//[ \\t]*(.*)"))
            {
                string meaning = Regex.Replace(m.Groups[2].Value, "\\s*\\([^()]*\\)", "").Trim();
                int doubled = meaning.IndexOf("//");
                if (doubled >= 0) meaning = meaning.Substring(0, doubled).Trim();
                list.Add((m.Groups[1].Value, meaning.Replace("|", "\\|")));
            }
            return list;
        }

        // The settings read by this code (spec.x), following helpers built from the same spec one level deep.
        private static List<string> Fields(string code)
        {
            var found = new SortedSet<string>(System.StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(code, "\\bspec\\??\\.(\\w+)")) found.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(code, "new (\\w+)\\(spec\\)"))
            {
                string helper = ClassSource(m.Groups[1].Value);
                foreach (Match h in Regex.Matches(helper, "\\bspec\\??\\.(\\w+)")) found.Add(h.Groups[1].Value);
            }
            return found.ToList();
        }

        private static string ClassSource(string type)
        {
            foreach (string file in Directory.GetFiles(EngineFolder(), "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                if (Regex.IsMatch(text, "\\b(class|struct) " + type + "\\b")) return text;
            }
            return "";
        }

        private static string Source(string relative) => File.ReadAllText(Path.Combine(EngineFolder(), relative));

        private static string Between(string doc)
        {
            int a = doc.IndexOf(Begin), b = doc.IndexOf(End);
            return a < 0 || b < a ? "" : doc.Substring(a + Begin.Length, b - a - Begin.Length).TrimStart('\n').Replace("\r\n", "\n");
        }

        private static string Root()
        {
            for (var folder = new DirectoryInfo(Directory.GetCurrentDirectory()); folder != null; folder = folder.Parent)
                if (Directory.Exists(Path.Combine(folder.FullName, "Assets", "Scripts", "Engine"))) return folder.FullName;
            throw new DirectoryNotFoundException("Assets/Scripts/Engine was not found above the test folder.");
        }

        private static string EngineFolder() => Path.Combine(Root(), "Assets", "Scripts", "Engine");
        private static string DocPath() => Path.Combine(Root(), "Docs", "making-cards.md");
    }
}
