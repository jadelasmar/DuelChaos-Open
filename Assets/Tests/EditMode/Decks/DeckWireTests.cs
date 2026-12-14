using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace DuelChaos.Engine.Tests
{
    // The LAN's deck message: "name|main codes|extra codes". Input from a client is never trusted: the decoder is bounded and never throws.
    public class DeckWireTests
    {
        private static readonly List<string> Main = Enumerable.Range(0, 40).Select(i => "AAA" + (100 + i)).ToList();
        private static readonly List<string> Extra = new List<string> { "FUS001", "FUS002" };

        [Test]
        public void ADeckRoundTripsWithItsNameAndBothListsInOrder()
        {
            string body = DeckWire.Encode("My deck", Main, Extra);
            Assert.IsTrue(DeckWire.TryDecode(body, out string name, out var main, out var extra, out string error), error);
            Assert.AreEqual("My deck", name);
            CollectionAssert.AreEqual(Main, main);
            CollectionAssert.AreEqual(Extra, extra);
        }

        [Test]
        public void AnEmptyExtraDeckRoundTrips()
        {
            Assert.IsTrue(DeckWire.TryDecode(DeckWire.Encode("D", Main, new List<string>()), out _, out var main, out var extra, out string error), error);
            Assert.AreEqual(40, main.Count);
            Assert.AreEqual(0, extra.Count);
        }

        [Test]
        public void ANameCannotBreakTheMessageWhateverItHolds()
        {
            string body = DeckWire.Encode("a|b\nc\r\td," + new string('x', 100), Main, Extra);
            Assert.IsFalse(body.Contains("\n") || body.Contains("\r"));
            Assert.IsTrue(DeckWire.TryDecode(body, out string name, out var main, out var extra, out string error), error);
            Assert.LessOrEqual(name.Length, DeckWire.MaxNameChars);
            Assert.AreEqual(40, main.Count);
            Assert.AreEqual(2, extra.Count);
        }

        [Test]
        public void ABlankNameBecomesDeck()
        {
            Assert.IsTrue(DeckWire.TryDecode(DeckWire.Encode("  \n ", Main, Extra), out string name, out _, out _, out _));
            Assert.AreEqual("Deck", name);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("only a name")]
        [TestCase("a|b")]
        [TestCase("a|b|c|d")]
        [TestCase("a|AAA1,,AAA2|")]
        [TestCase("a|AAA1,AAA2,|")]
        public void AMalformedMessageIsRefusedWithAReasonAndNoException(string body)
        {
            Assert.IsFalse(DeckWire.TryDecode(body, out _, out var main, out var extra, out string error));
            Assert.IsNotEmpty(error);
            Assert.IsNull(main);
            Assert.IsNull(extra);
        }

        [Test]
        public void AnOversizeMessageIsRefusedBeforeItIsSplit()
        {
            string body = "a|" + new string('A', DeckWire.MaxBodyChars) + "|";
            Assert.IsFalse(DeckWire.TryDecode(body, out _, out _, out _, out string error));
            StringAssert.Contains("too large", error);
        }

        [Test]
        public void HugeCountsAreRefusedAndNoListIsBuilt()
        {
            string commas = "a|" + string.Join(",", Enumerable.Repeat("A", 1000)) + "|";   // 1000 entries in a short message
            Assert.Less(commas.Length, DeckWire.MaxBodyChars);
            Assert.IsFalse(DeckWire.TryDecode(commas, out _, out var main, out _, out string error));
            StringAssert.Contains("far more than a deck can hold", error);
            Assert.IsNull(main);
        }

        [Test]
        public void ExactlyTheLargestDeckIsAccepted()
        {
            var main = Enumerable.Range(0, 60).Select(i => "ABCDEFGHIJKLMNOP").ToList();   // 16 letters: the longest code
            var extra = Enumerable.Range(0, 15).Select(i => "ABCDEFGHIJKLMNOP").ToList();
            string body = DeckWire.Encode(new string('n', 40), main, extra);
            Assert.LessOrEqual(body.Length, DeckWire.MaxBodyChars, "the biggest legal deck fits in the cap");
            Assert.IsTrue(DeckWire.TryDecode(body, out _, out var m, out var e, out string error), error);
            Assert.AreEqual(60, m.Count);
            Assert.AreEqual(15, e.Count);
        }

        [Test]
        public void SeventySixEntriesAreRefused()
        {
            var main = Enumerable.Range(0, 76).Select(i => "A" + i).ToList();
            Assert.IsFalse(DeckWire.TryDecode(DeckWire.Encode("D", main, new List<string>()), out _, out _, out _, out _));
        }

        [Test]
        public void ACodeLongerThan16LettersSurvivesDecodingSoTheValidatorCanRefuseIt()
        {
            Assert.IsTrue(DeckWire.TryDecode("D|" + new string('Z', 40) + "|", out _, out var main, out _, out _));
            Assert.AreEqual(40, main[0].Length);
        }

        [Test]
        public void EveryTruncationOfAValidMessageIsAnAnswerNeverAnException()
        {
            string body = DeckWire.Encode("My deck", Main, Extra);
            for (int cut = 0; cut <= body.Length; cut++)
            {
                string part = body.Substring(0, cut);
                Assert.DoesNotThrow(() =>
                {
                    if (DeckWire.TryDecode(part, out _, out var m, out var e, out _)) Assert.LessOrEqual(m.Count + e.Count, DeckValidator.MaxEntries);
                }, "cut at " + cut);
            }
        }

        [Test]
        public void RandomBytesNeverThrowAndNeverGiveMoreThanTheCap()
        {
            var random = new Random(12345);
            var bytes = new byte[3000];
            for (int round = 0; round < 3000; round++)
            {
                int length = random.Next(0, bytes.Length);
                random.NextBytes(bytes);
                string text = Encoding.UTF8.GetString(bytes, 0, length);
                if (round % 3 == 0) text = text.Replace('�', '|');   // more of them reach the splitting
                if (round % 5 == 0) text = text.Replace('�', ',');
                Assert.DoesNotThrow(() =>
                {
                    if (DeckWire.TryDecode(text, out string name, out var m, out var e, out _))
                    {
                        Assert.LessOrEqual(m.Count + e.Count, DeckValidator.MaxEntries);
                        Assert.LessOrEqual(name.Length, DeckWire.MaxNameChars);
                    }
                }, "round " + round);
            }
        }

        [Test]
        public void ARepeatedSpamOfTheSameMessageCostsTheSameEveryTime()
        {
            string body = DeckWire.Encode("My deck", Main, Extra);
            for (int i = 0; i < 20000; i++) Assert.IsTrue(DeckWire.TryDecode(body, out _, out _, out _, out _));
        }
    }
}
