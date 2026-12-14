using System.Collections.Generic;
using System.Linq;
using System.Text;
using DuelChaos.Engine;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // What the host does with a deck message from a client: every deck is checked again with DeckValidator + DeckCatalog, nothing the client says is believed,
    // and the answer is a plain reason for that player. The decoder is bounded (DeckWireTests); these tests are about the rules and about hostile input.
    public class LanDeckCheckTests
    {
        private static SavedDeck Ground => CardFactory.PlayableStarterDecks()[0];
        private static SavedDeck Sky => CardFactory.PlayableStarterDecks().First(d => d.name == "Sky");

        private static string Body(string name, IEnumerable<string> main, IEnumerable<string> extra) => DeckWire.Encode(name, main.ToList(), extra.ToList());

        [Test]
        public void AValidDeckIsAcceptedWithItsListsAndName()
        {
            Assert.IsTrue(LanDeckCheck.TryAccept(Body("Mine", Ground.main, Ground.extra), out var deck, out string refusal), refusal);
            Assert.AreEqual("Mine", deck.Name);
            CollectionAssert.AreEqual(Ground.main, deck.Main);
            CollectionAssert.AreEqual(Ground.extra, deck.Extra);
        }

        [Test]
        public void AnUnknownCodeIsRefusedAndNamed()
        {
            var main = Ground.main.Take(39).Append("ZZZ999");
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("D", main, new string[0]), out var deck, out string refusal));
            StringAssert.Contains("ZZZ999", refusal);
            Assert.IsNull(deck);
        }

        [Test]
        public void MoreThan75CardsAreRefused()
        {
            var main = Enumerable.Repeat(Ground.main[0], 76);
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("D", main, new string[0]), out _, out string refusal));
            Assert.IsNotEmpty(refusal);
        }

        [Test]
        public void ACodeLongerThan16CharactersIsRefusedAndCutInTheMessage()
        {
            string longCode = new string('Q', 17);
            var main = Ground.main.Take(39).Append(longCode);
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("D", main, new string[0]), out _, out string refusal));
            StringAssert.DoesNotContain(longCode, refusal);
            StringAssert.Contains("not in the game", refusal);
        }

        [Test]
        public void TooFewCardsAreRefusedWithTheMinimum()
        {
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("D", Ground.main.Take(39), new string[0]), out _, out string refusal));
            StringAssert.Contains("minimum is 40", refusal);
        }

        [Test]
        public void MoreThanThreeCopiesOfOneNameAreRefused()
        {
            var main = Ground.main.Take(36).Concat(Enumerable.Repeat("AAA", 0)).ToList();
            string code = DeckCatalog.Pool.First(c => !DeckCatalog.IsExtra(c.image_code) && !main.Contains(c.image_code)).image_code;
            main.AddRange(Enumerable.Repeat(code, 4));
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("D", main, new string[0]), out _, out string refusal));
            StringAssert.Contains("maximum is 3", refusal);
        }

        [Test]
        public void ACardThatIsNotAFusionMonsterCannotBeInTheExtraDeck()
        {
            string notFusion = DeckCatalog.Pool.First(c => !DeckCatalog.IsExtra(c.image_code) && !Ground.main.Contains(c.image_code)).image_code;
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("D", Ground.main, new[] { notFusion }), out _, out string refusal));
            StringAssert.Contains("extra deck", refusal.ToLowerInvariant());
        }

        [Test]
        public void AClaimOfBeingValidInTheNameChangesNothing()
        {
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("VALID valid=true", Ground.main.Take(12), new string[0]), out _, out string refusal));
            StringAssert.Contains("minimum is 40", refusal);
        }

        [Test]
        public void ManyProblemsGiveOneShortReasonNotAWall()
        {
            var main = Enumerable.Range(0, 30).Select(i => "NOPE" + i);
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("D", main, new string[0]), out _, out string refusal));
            Assert.LessOrEqual(refusal.Length, 200);
            StringAssert.Contains("more problem", refusal);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("garbage")]
        [TestCase("a|b")]
        [TestCase("a|b|c|d")]
        public void AMalformedMessageIsRefusedWithAReason(string body)
        {
            Assert.IsFalse(LanDeckCheck.TryAccept(body, out var deck, out string refusal));
            Assert.IsNotEmpty(refusal);
            Assert.IsNull(deck);
        }

        [Test]
        public void AHugeMessageIsRefusedWithoutBeingRead()
        {
            Assert.IsFalse(LanDeckCheck.TryAccept("D|" + new string('A', 5_000_000) + "|", out _, out string refusal));
            StringAssert.Contains("too large", refusal);
        }

        [Test]
        public void RandomBytesAndMutatedDecksNeverThrowAndNeverGetAnInvalidDeckThrough()
        {
            var random = new System.Random(2024);
            var bytes = new byte[2600];
            string valid = Body("Mine", Ground.main, Ground.extra);
            for (int round = 0; round < 2500; round++)
            {
                string text;
                if (round % 2 == 0) { random.NextBytes(bytes); text = Encoding.UTF8.GetString(bytes, 0, random.Next(0, bytes.Length)); }
                else
                {
                    var chars = valid.ToCharArray();   // a valid message with a few characters broken
                    for (int k = 0; k < 1 + round % 5; k++) chars[random.Next(chars.Length)] = (char)random.Next(32, 127);
                    text = new string(chars);
                }
                bool accepted = false;
                SeatDeck deck = null;
                Assert.DoesNotThrow(() => accepted = LanDeckCheck.TryAccept(text, out deck, out _), "round " + round);
                if (accepted) Assert.AreEqual(0, DeckValidator.Validate(deck.Main, deck.Extra, DeckCatalog.NameOf).Count, "round " + round);
            }
        }

        [Test]
        public void SpamOfTheSameMessageAnswersTheSameEveryTime()
        {
            string valid = Body("Mine", Ground.main, Ground.extra), invalid = Body("Mine", Ground.main.Take(10), new string[0]);
            for (int i = 0; i < 3000; i++)
            {
                Assert.IsTrue(LanDeckCheck.TryAccept(valid, out _, out _));
                Assert.IsFalse(LanDeckCheck.TryAccept(invalid, out _, out _));
            }
        }

        // ---- unparked (Part 3) ----
        [Test]
        public void ADeckWithAnExtraDeckIsAccepted()
        {
            Assert.IsTrue(LanDeckCheck.TryAccept(Body("H", Sky.main, Sky.extra), out var deck, out string refusal), refusal);
            Assert.AreEqual(2, deck.Extra.Count);
        }
        [Test]
        public void AnExtraDeckOver15IsRefused()
        {
            var fusions = DeckCatalog.Pool.Where(c => DeckCatalog.IsExtra(c.image_code)).Select(c => c.image_code).ToList();
            var fusion = Enumerable.Range(0, 16).Select(i => fusions[i % fusions.Count]).ToList();   // (two Fusion cards: the size is checked before the copies)
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("D", Ground.main, fusion), out _, out string refusal));
            StringAssert.Contains("Extra deck has 16", refusal);
        }
        [Test]
        public void EveryTruncationOfAValidMessageIsHandledAndAnythingAcceptedIsReallyValid()
        {
            string body = Body("Mine", Sky.main, Sky.extra);
            for (int cut = 0; cut <= body.Length; cut++)
            {
                bool accepted = false;
                SeatDeck deck = null;
                Assert.DoesNotThrow(() => accepted = LanDeckCheck.TryAccept(body.Substring(0, cut), out deck, out _), "cut at " + cut);
                if (accepted) Assert.AreEqual(0, DeckValidator.Validate(deck.Main, deck.Extra, DeckCatalog.NameOf).Count, "cut at " + cut);
            }
        }
        [Test]
        public void MoreThanSixtyMainCardsAreRefusedWithTheMaximum()
        {
            var main = DeckCatalog.Pool.Where(c => !DeckCatalog.IsExtra(c.image_code)).Take(21)
                                  .SelectMany(c => Enumerable.Repeat(c.image_code, 3)).ToList();   // 63 cards, three copies of 21: no copy limit is hit
            Assert.IsFalse(LanDeckCheck.TryAccept(Body("D", main, new string[0]), out _, out string refusal));
            StringAssert.Contains("maximum is 60", refusal);
        }

    }
}
