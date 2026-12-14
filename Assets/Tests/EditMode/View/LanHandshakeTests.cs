using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The join message carries the protocol version and the catalogue fingerprint. A build that does not match is refused with a message, never a hang or a crash.
    public class LanHandshakeTests
    {
        [Test]
        public void AHelloRoundTripsEvenWhenTheNameHoldsABar()
        {
            string body = LanHandshake.Hello("dev1", "Ana|Bo", "0123456789abcdef", "fedcba9876543210");
            Assert.IsTrue(LanHandshake.TryParse(body, out int version, out string build, out string fingerprint, out string device, out string name));
            Assert.AreEqual(LanHandshake.Version, version);
            Assert.AreEqual("fedcba9876543210", build);
            Assert.AreEqual("0123456789abcdef", fingerprint);
            Assert.AreEqual("dev1", device);
            Assert.AreEqual("Ana|Bo", name);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("x")]
        [TestCase("3")]
        [TestCase("3|build")]
        [TestCase("3|build|fp")]
        [TestCase("3|build|fp|dev")]
        [TestCase("three|build|fp|dev|name")]
        [TestCase("-1|build|fp|dev|name")]
        [TestCase("99999999999999999999|build|fp|dev|name")]
        public void ADamagedHelloIsNotParsed(string body)
        {
            Assert.IsFalse(LanHandshake.TryParse(body, out _, out _, out _, out _, out _));
        }

        // The hello of the build before this one (version 2, no build field) has fewer parts. It must still reach the version check: a refusal with the reason,
        // not "damaged".
        [Test]
        public void AHelloOfAnOlderVersionIsParsedFarEnoughToBeRefusedAsAnOldVersion()
        {
            Assert.IsTrue(LanHandshake.TryParse("2|0123456789abcdef|dev|Ana", out int version, out _, out _, out _, out _));
            Assert.AreEqual(2, version);
            Assert.IsTrue(LanHandshake.TryParse("1|whatever", out version, out _, out _, out _, out _));
            StringAssert.Contains("different version of the game", LanHandshake.Check(version, "x", "y").ToLowerInvariant());
        }

        [Test]
        public void ADifferentBuildIsRefusedWithTheVersionMessageEvenWhenTheCardSetMatches()
        {
            Assert.AreEqual("Different version of the game; update the game.", LanHandshake.Check(LanHandshake.Version, "abc", "abc", "b1", "b2"));
        }

        [Test]
        public void TheBuildIsCheckedAfterTheProtocolVersionAndBeforeTheCardSet()
        {
            Assert.AreEqual("Different version of the game; update the game.", LanHandshake.Check(LanHandshake.Version, "other-cards", "abc", "b1", "b2"), "build before card set");
            StringAssert.Contains("yours", LanHandshake.Check(LanHandshake.Version + 1, "abc", "abc", "b1", "b2"), "protocol version before build");
            Assert.AreEqual("", LanHandshake.Check(LanHandshake.Version, "abc", "abc", "b1", "b1"));
            Assert.AreEqual("Different card set; update the game.", LanHandshake.Check(LanHandshake.Version, "abc", "abd", "b1", "b1"));
        }

        [Test]
        public void TheHelloOfThisBuildCarriesTheBuildAndTheProtocolVersionIsNewerThanTheBuildlessHello()
        {
            Assert.GreaterOrEqual(LanHandshake.Version, 3, "version 2 was the hello without a build");
            StringAssert.Contains("|b-123|", LanHandshake.Hello("d", "n", "fp", "b-123"));
        }

        [Test]
        public void ThisBuildIsAcceptedByItself()
        {
            Assert.AreEqual("", LanHandshake.Check(LanHandshake.Version, "abc", "abc"));
        }

        [Test]
        public void ADifferentCardSetIsRefusedWithAMessageThatTellsToUpdate()
        {
            StringAssert.Contains("different card set; update the game", LanHandshake.Check(LanHandshake.Version, "abc", "abd").ToLowerInvariant());
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(LanHandshake.Version + 1)]
        public void ADifferentProtocolVersionIsRefusedBeforeTheCardSetIsLookedAt(int version)
        {
            string message = LanHandshake.Check(version, "other", "abc");
            StringAssert.Contains("update the game", message.ToLowerInvariant());
            StringAssert.DoesNotContain("card set", message.ToLowerInvariant(), "the version is the first thing that is wrong");
        }

        [Test]
        public void TheVersionIsNewerThanTheOldPathHandshakeAndTheNewHelloHasAnotherTypeSoAnOldHostDropsItAtOnce()
        {
            Assert.GreaterOrEqual(LanHandshake.Version, 2);
            Assert.AreNotEqual("hello", LanHandshake.HelloType, "an old host answers an unknown first line by closing: no old host can take a new client in by mistake");
        }

        [Test]
        public void TheMessagesForAnOldBuildAreClearAndTellToUpdate()
        {
            StringAssert.Contains("update the game", LanHandshake.OldClientRefusal.ToLowerInvariant());
            StringAssert.Contains("update the game", LanHandshake.OldHostMessage.ToLowerInvariant());
        }
    }
}
