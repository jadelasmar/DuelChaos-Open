using System.IO;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The card viewer shows the card's own text only; the engine's effect status is a development note (Card Lab).
    public class CardTextTests
    {
        private static readonly string[] StatusWords = { "REAL EFFECT", "NOT BUILT" };

        private static Card First(EffectStatus status)
        {
            if (status == EffectStatus.Real) return CardDatabase.All.Select(CardFactory.FromData).First(c => c.EffectStatus == status);
            // Every sample card is built: a not-built card is made from a copy of a real card whose effect setting no block knows. The copy keeps the code, so the viewer finds the real text.
            var source = CardDatabase.All.First(d => d.stats.category == "Monster" && d.stats.monster_kind != "Normal");
            var copy = JsonUtility.FromJson<CardData>(JsonUtility.ToJson(source));
            copy.effects = new[] { new EffectSpec { block = "NoSuchBlock" } };
            return CardFactory.FromData(copy);
        }

        [TestCase(EffectStatus.Real)]
        [TestCase(EffectStatus.NotBuilt)]
        public void TheViewerTextOfARealCardIsItsDescriptionWithNoStatusWords(EffectStatus status)
        {
            var card = First(status);
            var data = CardText.DataOf(card);
            // The viewer's description is CardText.Body plus the optional "extra" line, which no player-facing caller fills with the status.
            Assert.AreEqual(data.description, CardText.Body(card));
            StringAssert.Contains(data.stats.card_type, CardText.ViewerType(card));
            foreach (string word in StatusWords) StringAssert.DoesNotContain(word, CardText.Body(card) + CardText.ViewerType(card), word);
        }

        // Release scan: every line that holds a status string is inside an #if DEVTOOLS block (or a file that starts with one), so a release build cannot reach it.
        [Test, Category("ReleaseScan")]
        public void TheEffectStatusStringsAreOnlyCompiledIntoDevBuilds()
        {
            var files = Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Replace('\\', '/').Contains("/Editor/"));
            var leaks = new System.Collections.Generic.List<string>();
            foreach (string file in files)
            {
                var lines = File.ReadAllLines(file);
                bool wholeFile = lines.Length > 0 && lines.Take(3).Any(l => l.Trim() == "#if DEVTOOLS || UNITY_EDITOR");
                int depth = 0;
                foreach (string line in lines)
                {
                    string t = line.Trim();
                    if (t.StartsWith("#if")) depth++;
                    else if (t.StartsWith("#endif")) depth--;
                    else if (!wholeFile && depth == 0 && !t.StartsWith("//")
                             && (t.Contains("\"REAL EFFECT") || t.Contains("\"PLACEHOLDER") || t.Contains("\"NOT BUILT") || t.Contains("CardText.EffectLine")))
                        leaks.Add(Path.GetFileName(file) + ": " + t);
                }
            }
            CollectionAssert.IsEmpty(leaks, "status strings or EffectLine outside #if DEVTOOLS");
        }

        // ---- unparked (Part 3) ----
        [Test]
        public void TheDevStatusLineNamesTheStatusOnlyInDevBuilds()
        {
            StringAssert.StartsWith("REAL EFFECT", CardText.EffectLine(First(EffectStatus.Real)));
            StringAssert.StartsWith("NOT BUILT", CardText.EffectLine(First(EffectStatus.NotBuilt)));
            Assert.AreEqual("", CardText.EffectLine(CardFactory.FromCode("N01")), "a Normal monster has no effect to report");
        }

    }
}
