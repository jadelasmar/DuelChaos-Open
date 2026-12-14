using System.Linq;
using NUnit.Framework;

namespace DuelChaos.Engine.Tests
{
    public class DeckTextTests
    {
        private static readonly string[] File =
        {
            "# Jad deck", "some note without a bar",
            "## Monsters (2)", "2 Alpha | AAA001 | Monster", "1 Beta | BBB002 | Monster",
            "## Spells (1)", "1 Gamma | GGG003 | Spell",
            "## Extra Deck (1)", "1 Fuse | FFF004 | Fusion",
            "## Not in the current deck (kept)", "3 Old | OOO005 | Monster",
        };

        [Test]
        public void Parse_splits_the_sections_and_expands_counts()
        {
            var deck = DeckText.Parse(File);
            Assert.AreEqual(new[] { "AAA001", "AAA001", "BBB002", "GGG003" }, deck.Main.ToArray());
            Assert.AreEqual(new[] { "FFF004" }, deck.Extra.ToArray());
            Assert.AreEqual(new[] { "OOO005", "OOO005", "OOO005" }, deck.Other.ToArray());
        }

        [Test]
        public void Parse_ignores_notes_blank_lines_and_bad_counts() =>
            Assert.AreEqual(new[] { "AAA001" }, DeckText.Parse(new[] { "", "note", "x Bad | BAD001", "0 Zero | ZZZ000", "1 Alpha | AAA001" }).Main.ToArray());

        [Test]
        public void Parse_accepts_windows_line_ends() =>
            Assert.AreEqual(new[] { "AAA001" }, DeckText.Parse(new[] { "1 Alpha | AAA001 | Monster\r" }).Main.ToArray());

        [Test]
        public void Import_of_a_valid_list_succeeds()
        {
            Assert.IsTrue(DeckText.TryImport(string.Join("\n", File), out var deck, out string error), error);
            Assert.AreEqual(4, deck.Main.Count);
            Assert.IsEmpty(error);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   \n  ")]
        [TestCase("just a note\nand another")]
        public void Import_without_cards_fails(string text)
        {
            Assert.IsFalse(DeckText.TryImport(text, out var deck, out string error));
            Assert.IsNotEmpty(error);
            Assert.IsNull(deck);
        }

        [Test]
        public void Import_over_64_kb_fails_before_parsing()
        {
            string text = "1 A | AAA001\n" + new string('x', DeckText.MaxChars);
            Assert.IsFalse(DeckText.TryImport(text, out _, out string error));
            StringAssert.Contains("large", error);
        }

        [Test]
        public void Import_of_200_lines_works_and_201_fails()
        {
            string Lines(int n) => string.Join("\n", Enumerable.Range(0, n).Select(i => i == 0 ? "1 A | AAA001" : "note"));
            Assert.IsTrue(DeckText.TryImport(Lines(DeckText.MaxLines), out _, out _));
            Assert.IsFalse(DeckText.TryImport(Lines(DeckText.MaxLines + 1), out _, out string error));
            StringAssert.Contains("lines", error);
        }

        [Test]
        public void Import_with_a_huge_count_fails_without_allocating_it()
        {
            Assert.IsFalse(DeckText.TryImport("2000000000 A | AAA001", out _, out string error));
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void Import_with_more_cards_than_a_deck_can_hold_fails()
        {
            string text = string.Join("\n", Enumerable.Range(0, 30).Select(i => "3 Card | C" + i.ToString("000")));   // 90 cards
            Assert.IsFalse(DeckText.TryImport(text, out _, out string error));
            StringAssert.Contains("cards", error);
        }

        [Test]
        public void Format_then_import_keeps_every_card()
        {
            var main = new[] { "AAA001", "BBB002", "AAA001", "GGG003" };
            var extra = new[] { "FFF004" };
            string text = DeckText.Format(main, extra, code => "Name " + code);
            Assert.IsTrue(DeckText.TryImport(text, out var deck, out string error), error);
            CollectionAssert.AreEquivalent(main, deck.Main);
            CollectionAssert.AreEqual(extra, deck.Extra);
            Assert.IsEmpty(deck.Other);
        }

        [Test]
        public void Format_writes_one_line_per_distinct_card() =>
            StringAssert.Contains("2 Name AAA001 | AAA001", DeckText.Format(new[] { "AAA001", "AAA001" }, new string[0], code => "Name " + code));

        [Test]
        public void Format_of_a_name_with_a_bar_stays_importable()
        {
            string text = DeckText.Format(new[] { "AAA001" }, new string[0], code => "A | B");
            Assert.IsTrue(DeckText.TryImport(text, out var deck, out string error), error);
            CollectionAssert.AreEqual(new[] { "AAA001" }, deck.Main);
        }
    }
}
