using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The relay transport's pure parts (what each HTTP status or close code means to a player) and the scan that keeps the friends key out of the logs.
    public class RelayWireTests
    {
        [TestCase(401, "", RelayFailure.WrongKey)]
        [TestCase(404, "", RelayFailure.RoomNotFound)]
        [TestCase(400, "", RelayFailure.RoomNotFound)]
        [TestCase(429, "", RelayFailure.TooManyTries)]
        [TestCase(500, "", RelayFailure.RelayUnavailable)]
        [TestCase(503, "", RelayFailure.RelayUnavailable)]
        [TestCase(409, "{\"error\":\"room full\"}", RelayFailure.RoomFull)]
        [TestCase(409, "{\"error\":\"the host is not connected\"}", RelayFailure.RoomNotFound)]
        public void AJoinersHttpStatusBecomesAReasonThePlayerCanRead(int status, string body, RelayFailure expected)
        {
            Assert.AreEqual(expected, RelayWire.FromStatus(status, true, body));
        }

        [Test]
        public void HostingTreatsEveryRefusalButTheKeyAndTheRateLimitAsTheRelayBeingUnavailable()
        {
            Assert.AreEqual(RelayFailure.WrongKey, RelayWire.FromStatus(401, false));
            Assert.AreEqual(RelayFailure.TooManyTries, RelayWire.FromStatus(429, false));
            Assert.AreEqual(RelayFailure.RelayUnavailable, RelayWire.FromStatus(409, false));
            Assert.AreEqual(RelayFailure.RelayUnavailable, RelayWire.FromStatus(404, false));
        }

        [TestCase(4001, RelayFailure.HostLeft)]
        [TestCase(4002, RelayFailure.RoomClosed)]
        [TestCase(4003, RelayFailure.RoomClosed)]
        [TestCase(4004, RelayFailure.Removed)]
        [TestCase(1008, RelayFailure.Removed)]   // the relay cut a joiner that sent too many lines
        [TestCase(1009, RelayFailure.Removed)]   // ... or one line that was too long (it does this before the host can say K<id> limit)
        [TestCase(1006, RelayFailure.RelayUnavailable)]
        [TestCase(1001, RelayFailure.RelayUnavailable)]
        [TestCase(1012, RelayFailure.RelayUnavailable)]
        [TestCase(1000, RelayFailure.RelayUnavailable)]
        public void ACloseOfTheSocketIsEitherTheHostLeavingOrTheRelayGoingAway(int code, RelayFailure expected)
        {
            Assert.AreEqual(expected, RelayWire.FromClose(code));
        }

        [TestCase("k7qpm", "K7QPM", true)]
        [TestCase(" K7QPM ", "K7QPM", true)]
        [TestCase("K7QP", "K7QP", false)]
        [TestCase("K7QPM2", "K7QPM2", false)]
        [TestCase("K7QPO", "K7QPO", false)]   // no O, I, 0 or 1
        [TestCase("K7QP1", "K7QP1", false)]
        [TestCase("", "", false)]
        [TestCase(null, "", false)]
        public void RoomCodesAreNormalisedAndCheckedLikeTheRelaysOwn(string typed, string normal, bool valid)
        {
            Assert.AreEqual(normal, RelayWire.NormalizeCode(typed));
            Assert.AreEqual(valid, RelayWire.IsCode(RelayWire.NormalizeCode(typed)));
        }

        [TestCase("https://r.example.workers.dev", "/rooms/ABCDE/join", "wss://r.example.workers.dev/rooms/ABCDE/join")]
        [TestCase("http://127.0.0.1:8787", "/rooms/ABCDE/host?token=t", "ws://127.0.0.1:8787/rooms/ABCDE/host?token=t")]
        public void TheSocketAddressUsesWssForHttpsAndWsForHttp(string url, string path, string expected)
        {
            Assert.AreEqual(expected, RelayWire.WebSocketUri(url, path).ToString());
        }

        // The Editor never strips code, so no test sees this: a Windows player without these entries cannot make any HTTPS or WebSocket call
        // ("Error Initializing the configuration system"). The real proof is the built player: run it with -relayselfcheck (RelaySelfCheck.cs).
        [Test]
        public void LinkXmlKeepsWhatTheNetworkStackCreatesByReflection()
        {
            string xml = File.ReadAllText(Path.Combine(Application.dataPath, "link.xml"));
            StringAssert.Contains("fullname=\"System.Configuration\"", xml);
            StringAssert.Contains("fullname=\"System.Net.Configuration\"", xml);
        }

        // ---- the key never reaches a log, an address or a file of the game

        [Test]
        public void TheLoggedExceptionChainShowsEveryLevelAndNeverTheKeyOrTheRoomToken()
        {
            const string key = "sekrit-key-123";
            var inner = new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionRefused);
            var middle = new System.Net.WebSockets.WebSocketException("Unable to connect, header " + key, inner);
            var outer = new System.InvalidOperationException("outer " + key, middle);
            string text = RelayConnection.Redact(outer, key, new System.Uri("wss://relay.example.dev/rooms/ABCDE/host?token=hosttoken"));
            StringAssert.DoesNotContain(key, text);
            StringAssert.DoesNotContain("hosttoken", text);
            StringAssert.Contains("InvalidOperationException", text);
            StringAssert.Contains("WebSocketException", text);
            StringAssert.Contains("SocketException", text);
            StringAssert.Contains("ConnectionRefused", text);
            StringAssert.Contains("wss://relay.example.dev:443", text);
        }

        private static string Net(string name) => Path.Combine(Application.dataPath, "Scripts/View/Net", name);

        private static string[] NetSources => Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts/View/Net"), "*.cs");

        [Test]
        public void NoLogLineInTheNetCodeCanPrintTheKeyAConfigOrAnException_WithoutRedacting()
        {
            foreach (string file in NetSources)
            {
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (!Regex.IsMatch(line, "Debug\\.Log(Warning|Error)?\\(")) continue;
                    if (!line.Contains("Redact")) Assert.IsFalse(Regex.IsMatch(line, "\\bKey\\b|\\bconfig\\b|settings\\b|RelayConfig|RelaySettings"), $"{Path.GetFileName(file)}:{i + 1} logs the key or a config: {line.Trim()}");
                    if (Path.GetFileName(file).StartsWith("Relay") && (line.Contains("(e)") || line.Contains(", e)") || line.Contains("e.Message") || line.Contains("e.ToString")))
                        Assert.IsTrue(line.Contains("Redact"), $"{Path.GetFileName(file)}:{i + 1} logs an exception of the relay without Redact: {line.Trim()}");
                }
            }
        }

        [Test]
        public void TheKeyTravelsOnlyAsARequestHeaderNeverInAnAddress()
        {
            foreach (string file in NetSources)
            {
                string text = File.ReadAllText(file);
                StringAssert.DoesNotContain("?key=", text, Path.GetFileName(file));
                StringAssert.DoesNotContain("&key=", text, Path.GetFileName(file));
            }
            StringAssert.Contains("SetRequestHeader(\"X-Relay-Key\"", File.ReadAllText(Net("RelayConnection.cs")));
        }

        [Test]
        public void TheKeyIsReadAndWrittenOnlyInTheSettingsClassAndNoKeyOrSecretIsInTheSource()
        {
            var users = Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("DuelChaos.RelayKey")).Select(Path.GetFileName).ToArray();
            CollectionAssert.AreEqual(new[] { "RelaySettings.cs" }, users);
            var settings = File.ReadAllText(Net("RelaySettings.cs"));
            StringAssert.Contains("GetString(KeyPref, \"\")", settings, "the key defaults to empty");
            StringAssert.Contains("GetString(UrlPref, DefaultUrl)", settings, "the address falls back to the default");
            Assert.AreEqual("", RelaySettings.DefaultUrl, "no relay is built in: each group runs its own");
        }
    }
}
