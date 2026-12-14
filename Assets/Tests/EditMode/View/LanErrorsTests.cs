using System;
using System.Net.Sockets;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // Joining a LAN game fails with one plain sentence (no network product named) and a Details line with the reason (Jad, 2026-11-16).
    public class LanErrorsTests
    {
        private static string Of(Exception e, bool timedOut = false) => LanErrors.Details(e, timedOut, "192.168.1.20", 27777);

        [TestCase(SocketError.ConnectionRefused, "refused")]
        [TestCase(SocketError.HostUnreachable, "no route")]
        [TestCase(SocketError.NetworkUnreachable, "no route")]
        [TestCase(SocketError.HostNotFound, "bad address")]
        [TestCase(SocketError.AddressNotAvailable, "bad address")]
        [TestCase(SocketError.ConnectionReset, "ConnectionReset")]
        public void TheDetailsNameTheSocketReasonAndTheAddress(SocketError code, string words)
        {
            Assert.AreEqual($"Details: {words} (192.168.1.20:27777)", Of(new SocketException((int)code)));
        }

        // Jad's phone test (2026-11-17): the join timed out although ping worked. The Details name the address and port tried and what blocks it; no fix is promised.
        [Test]
        public void ATimeoutNamesTheAddressThePortAndTheWindowsPublicProfile()
        {
            foreach (string details in new[] { Of(null, timedOut: true), Of(new SocketException((int)SocketError.TimedOut)) })
            {
                StringAssert.StartsWith("Details: timed out (192.168.1.20:27777). ", details);
                StringAssert.Contains("Windows", details);
                StringAssert.Contains("Public", details);
                Assert.IsFalse(details.Contains("\n"), "one line");
            }
        }

        [TestCase(LanHandshake.OtherBuildRefusal, "wrong version")]
        [TestCase(LanHandshake.OldClientRefusal, "wrong version")]
        [TestCase("Different version of the game (yours 2, the host's 3); update the game.", "wrong version")]
        [TestCase("Different card set; update the game.", "wrong version")]
        [TestCase(LanHandshake.OldHostMessage, "connected, but no answer to the join message")]
        [TestCase("The game is full.", "refused by the host")]
        public void AHostThatSaysNoGetsADetailsLineWithTheAddressAndTheReason(string message, string reason)
        {
            Assert.AreEqual($"{message}\nDetails: {reason} (192.168.1.102:27778)", LanErrors.Refused(message, "192.168.1.102:27778"));
        }

        [Test]
        public void AMessageThatHasItsDetailsKeepsThem()
        {
            string failure = LanErrors.Failure(null, true, "1.2.3.4", 1);
            Assert.AreEqual(failure, LanErrors.Refused(failure, "5.6.7.8:9"));
        }

        [Test]
        public void TheHostLineNamesTheRealPortAndWarnsWhenItIsNotTheUsualOne()
        {
            string usual = LanDiscovery.HostIpsText("192.168.1.5", NetSession.DefaultPort), moved = LanDiscovery.HostIpsText("192.168.1.5", NetSession.DefaultPort + 1);
            StringAssert.Contains("port 27777", usual);
            Assert.IsFalse(usual.Contains("\n"), "nothing to warn about");
            StringAssert.Contains("port 27778", moved);
            StringAssert.Contains("joiners must type 27778 in the Port field", moved.Split('\n')[1]);
        }

        [Test]
        public void AFaultedConnectTaskIsUnwrapped()
        {
            var wrapped = new AggregateException(new SocketException((int)SocketError.ConnectionRefused));
            StringAssert.Contains("refused", Of(wrapped));
        }

        [Test]
        public void ATimeoutAndABadAddressAndAClosedConnectionHaveTheirOwnWords()
        {
            StringAssert.Contains("timed out", Of(null, timedOut: true));
            StringAssert.Contains("bad address", Of(new FormatException()));
            StringAssert.Contains("connection closed", Of(null));
        }

        [Test]
        public void TheMessageIsOneSentenceAboutWiFiAndHostThenTheDetailsLine()
        {
            string text = LanErrors.Failure(new SocketException((int)SocketError.TimedOut), false, "10.0.0.5", 27777);
            var lines = text.Split('\n');
            Assert.AreEqual(2, lines.Length);
            Assert.AreEqual("Can't reach the host. Check that both devices are on the same Wi-Fi and that the host has pressed Host.", lines[0]);
            StringAssert.StartsWith("Details: ", lines[1]);
            Assert.AreEqual(LanErrors.CannotReach, NetSession.CannotReach);
        }

        // No message a player can read on the LAN screens names a network product.
        [Test]
        public void NoLanTextNamesANetworkProduct()
        {
            var texts = new[] { LanErrors.CannotReach, LanErrors.Failure(null, true, "1.2.3.4", 1), LanHandshake.OldHostMessage, LanDiscovery.NoGameFoundText, LanDiscovery.HostIpsText("192.168.1.5", 27777) };
            foreach (var text in texts)
                foreach (var product in new[] { "ZeroTier", "Hamachi", "Tailscale", "Radmin", "WireGuard", "VPN" })
                    StringAssert.DoesNotContain(product, text, text);
        }
    }
}
