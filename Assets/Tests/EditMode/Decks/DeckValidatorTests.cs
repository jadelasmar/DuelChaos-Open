using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.Engine.Tests
{
    public class DeckValidatorTests
    {
        // Code "C07" has the name "Card 07"; "X" is not in the game.
        private static string NameOf(string code) => code != null && code.StartsWith("C") ? "Card " + code.Substring(1) : null;

        private static List<string> Codes(int count, int copies = 3, string prefix = "C") => Enumerable.Range(0, count).Select(i => prefix + (i / copies).ToString("00")).ToList();

        private static DeckProblemKind[] Kinds(List<string> main, List<string> extra = null, System.Func<string, string> nameOf = null) =>
            DeckValidator.Validate(main, extra ?? new List<string>(), nameOf ?? NameOf).Select(p => p.Kind).ToArray();

        [Test] public void Forty_cards_with_three_copies_is_valid() => Assert.IsEmpty(Kinds(Codes(40)));
        [Test] public void Sixty_cards_is_valid() => Assert.IsEmpty(Kinds(Codes(60)));
        [Test] public void Thirty_nine_cards_is_too_small() => Assert.AreEqual(new[] { DeckProblemKind.MainTooSmall }, Kinds(Codes(39)));
        [Test] public void Sixty_one_cards_is_too_large() => Assert.AreEqual(new[] { DeckProblemKind.MainTooLarge }, Kinds(Codes(61)));
        [Test] public void Null_lists_do_not_throw() => Assert.AreEqual(new[] { DeckProblemKind.MainTooSmall }, DeckValidator.Validate(null, null, NameOf).Select(p => p.Kind).ToArray());

        [Test]
        public void Four_copies_of_one_card_is_reported_with_its_name()
        {
            var main = Codes(40); main[39] = "C00";
            var problems = DeckValidator.Validate(main, new List<string>(), NameOf);
            Assert.AreEqual(1, problems.Count);
            Assert.AreEqual(DeckProblemKind.TooManyCopies, problems[0].Kind);
            Assert.AreEqual("Card 00", problems[0].Detail);
            Assert.AreEqual(4, problems[0].Count);
        }

        [Test]
        public void Copies_count_by_name_not_by_code()
        {
            var main = Codes(40); main[38] = "C00"; main[39] = "ALT";   // two codes, one name
            string Alias(string code) => code == "ALT" ? "Card 00" : NameOf(code);
            Assert.AreEqual(new[] { DeckProblemKind.TooManyCopies }, Kinds(main, null, Alias));
        }

        [Test]
        public void Copies_count_over_main_and_extra_together()
        {
            var main = Codes(40);   // C00 x3 already
            Assert.AreEqual(new[] { DeckProblemKind.TooManyCopies }, Kinds(main, new List<string> { "C00" }));
        }

        [Test]
        public void Unknown_code_is_reported_with_the_code()
        {
            var main = Codes(40); main[0] = "X";
            var problems = DeckValidator.Validate(main, new List<string>(), NameOf);
            Assert.AreEqual(1, problems.Count);
            Assert.AreEqual(DeckProblemKind.UnknownCard, problems[0].Kind);
            Assert.AreEqual("X", problems[0].Detail);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("C1234567890123456789")]   // longer than MaxCodeLength
        public void Empty_null_or_overlong_code_is_unknown_without_a_lookup(string code)
        {
            var main = Codes(40); main[0] = code;
            int lookups = 0;
            var problems = DeckValidator.Validate(main, new List<string>(), c => { lookups++; return NameOf(c); });
            Assert.IsTrue(problems.Any(p => p.Kind == DeckProblemKind.UnknownCard));
            Assert.AreEqual(39, lookups);
        }

        [Test] public void Fifteen_extra_cards_is_valid() => Assert.IsEmpty(Kinds(Codes(40), Codes(15, 1, "C9")));
        [Test] public void Sixteen_extra_cards_is_too_large() => CollectionAssert.Contains(Kinds(Codes(40), Codes(16, 1, "C9")), DeckProblemKind.ExtraTooLarge);

        [Test]
        public void Several_problems_are_reported_together()
        {
            var kinds = Kinds(new List<string> { "X", "C00", "C00", "C00", "C00" });
            CollectionAssert.AreEquivalent(new[] { DeckProblemKind.MainTooSmall, DeckProblemKind.UnknownCard, DeckProblemKind.TooManyCopies }, kinds);
        }

        [Test]
        public void An_oversized_deck_is_refused_before_any_lookup()
        {
            int lookups = 0;
            var problems = DeckValidator.Validate(Codes(DeckValidator.MaxEntries + 1), new List<string>(), c => { lookups++; return NameOf(c); });
            Assert.AreEqual(new[] { DeckProblemKind.TooManyEntries }, problems.Select(p => p.Kind).ToArray());
            Assert.AreEqual(0, lookups);
        }

        [Test]
        public void Main_plus_extra_over_the_cap_is_refused_before_any_lookup()
        {
            int lookups = 0;
            var problems = DeckValidator.Validate(Codes(60), Codes(16, 1, "C9"), c => { lookups++; return NameOf(c); });
            Assert.AreEqual(new[] { DeckProblemKind.TooManyEntries }, problems.Select(p => p.Kind).ToArray());
            Assert.AreEqual(0, lookups);
        }

        [Test]
        public void Every_problem_has_a_readable_message() =>
            Assert.IsTrue(DeckValidator.Validate(new List<string> { "X" }, null, NameOf).All(p => p.ToString().Length > 10));
    }
}
