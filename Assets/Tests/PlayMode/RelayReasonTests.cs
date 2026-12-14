using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // What a player is told when online play cannot start or ends, and that the settings behave.
    public class RelayReasonTests : RelayRig
    {
        private IEnumerator JoinFails(Player player, RelayFailure expected)
        {
            yield return Until(() => player.Failed != null, "the join failed");
            Assert.AreEqual(expected, player.Failure, string.Join(" / ", Logs));
            Assert.AreEqual(RelayText.For(expected), player.Failed);
            Assert.IsFalse(player.GotLobby);
        }

        [UnityTest]
        public IEnumerator AWrongFriendsKeyIsSaidSoForJoiningAndForHosting()
        {
            yield return OpenRoom();
            yield return JoinFails(NewJoiner("Mo", config: new RelayConfig(Relay.Url, "not-the-key")), RelayFailure.WrongKey);
            var host = NewSession("device-wrong");
            Assert.IsTrue(host.HostOnline("Host", new RelayConfig(Relay.Url, "not-the-key")));
            yield return Until(() => host.Failure != RelayFailure.None, "hosting failed");
            Assert.AreEqual(RelayFailure.WrongKey, host.Failure);
            Assert.AreEqual("The friends key is wrong.", host.FailureText);
        }

        [UnityTest]
        public IEnumerator ACodeWithNoRoomOrABadlyWrittenCodeIsRoomNotFound()
        {
            yield return OpenRoom();
            yield return JoinFails(NewJoiner("Mo", code: "ZZZZZ"), RelayFailure.RoomNotFound);
            yield return JoinFails(NewJoiner("Mo2", code: "x1"), RelayFailure.RoomNotFound);
        }

        [UnityTest]
        public IEnumerator AFourthJoinerIsToldTheRoomIsFullAndTheOthersAreNotDisturbed()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo", "Cy");
            yield return JoinFails(NewJoiner("Dee"), RelayFailure.RoomFull);
            Assert.AreEqual(4, Host.Lobby.Count);
            Assert.IsTrue(Joiners.All(j => j.EndedWith == null));
        }

        [UnityTest]
        public IEnumerator ARelayThatCannotBeReachedOrRefusesEverythingIsRelayUnavailable()
        {
            var nobody = NewJoiner("Mo", code: "ABCDE", config: new RelayConfig("http://127.0.0.1:1", "k"));
            yield return JoinFails(nobody, RelayFailure.RelayUnavailable);

            Relay.RefuseEverything = true;   // as when the free plan's daily limit is used up
            var host = NewSession("device-down");
            Assert.IsTrue(host.HostOnline("Host", Config));
            yield return Until(() => host.Failure != RelayFailure.None, "hosting failed");
            Assert.AreEqual(RelayFailure.RelayUnavailable, host.Failure);
            Assert.IsNull(host.RoomCode);
        }

        [Test]
        public void WithoutAnAddressOrAKeyNothingStartsAndTheReasonSaysWhy()
        {
            var host = NewSession("device-none");
            Assert.IsFalse(host.HostOnline("Host", new RelayConfig("", "")));
            Assert.AreEqual(RelayFailure.NotConfigured, host.Failure);
            var joiner = NewSession("device-none2");
            Assert.IsFalse(joiner.JoinOnline("ABCDE", "Mo", new RelayConfig(Relay.Url, "")));
            Assert.AreEqual(RelayFailure.NotConfigured, joiner.Failure);
            StringAssert.Contains("friends key", joiner.FailureText);
        }

        [Test]
        public void TheKeyAndAddressAreKeptInPlayerPrefsAndTheKeyNeverShowsInAConfigsText()
        {
            string oldKey = RelaySettings.Key, oldUrl = RelaySettings.Url;
            try
            {
                RelaySettings.Key = "  secret-123  ";
                RelaySettings.Url = "relay.example.workers.dev/";
                Assert.AreEqual("secret-123", RelaySettings.Key);
                Assert.AreEqual("https://relay.example.workers.dev", RelaySettings.Url);
                Assert.AreEqual("secret-123", PlayerPrefs.GetString("DuelChaos.RelayKey"));
                var config = RelaySettings.Current;
                Assert.IsTrue(config.Complete);
                StringAssert.DoesNotContain("secret-123", config.ToString());
                RelaySettings.Key = "";
                Assert.IsFalse(RelaySettings.Current.Complete);
            }
            finally { RelaySettings.Key = oldKey; RelaySettings.Url = oldUrl; }
        }

        [UnityTest]
        public IEnumerator TheRelayGoingAwayInTheLobbyEndsTheJoinersAndTheHostWithTheRelayReason()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo");
            bool hostFailed = false;
            Host.OnlineFailed += _ => hostFailed = true;
            Relay.Crash();
            yield return Until(() => Joiners.All(j => j.EndedWith != null) && hostFailed, "everybody noticed");
            foreach (var j in Joiners)
            {
                Assert.AreEqual(RelayFailure.RelayUnavailable, j.Failure);
                Assert.AreEqual(RelayText.For(RelayFailure.RelayUnavailable), j.EndedWith);
            }
            Assert.AreEqual(RelayFailure.RelayUnavailable, Host.Failure);
        }

        [UnityTest]
        public IEnumerator AKeepAliveLineGoesOutWhenIdleAndNeverReachesTheGameOrTheLog()
        {
            RelayConnection.KeepAliveMilliseconds = 150;
            yield return OpenRoom();
            yield return SeatJoiners("Ana");
            var ana = Joiners[0];
            int commandsBefore = ana.Commands, logsBefore = Logs.Count, hostSeen = Host.LinesSeen, anaSeen = ana.Session.LinesSeen;
            string lobbyBefore = JsonUtility.ToJson(Host.Lobby);
            int hostChanges = 0;
            Host.Changed += () => hostChanges++;
            yield return Until(() => Relay.KeepAlivesFromJoiners >= 2 && Relay.KeepAlivesFromHost >= 2, "both sides sent two keepalives while idle");
            Assert.GreaterOrEqual(Relay.KeepAlivesFromJoiners, 2, "the joiner sends a keepalive when idle");
            Assert.GreaterOrEqual(Relay.KeepAlivesFromHost, 2, "the host sends one too");
            Assert.AreEqual(commandsBefore, ana.Commands, "no game command came of it");
            Assert.AreEqual(0, hostChanges, "the host's lobby logic never saw it");
            Assert.AreEqual(hostSeen, Host.LinesSeen, "the keepalive of the joiner never reached the host's game logic");
            Assert.AreEqual(anaSeen, ana.Session.LinesSeen, "the keepalive of the host never reached the joiner's game logic");
            Assert.AreEqual(lobbyBefore, JsonUtility.ToJson(Host.Lobby));
            Assert.AreEqual(logsBefore, Logs.Count, "nothing was logged");
            Assert.AreEqual(2, Host.Lobby.Count, "nobody was dropped for it");
            Assert.IsNull(ana.Failed);
        }

        [UnityTest]
        public IEnumerator AHugeBurstFromTheHostIsPacedUnderTheRelaysLimitArrivesInOrderAndDoesNotCutTheHost()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana");
            var ana = Joiners[0];
            int lobbies = 0;
            ana.Session.Changed += () => lobbies++;
            lobbies = 0;
            // 900 lobby lines in one frame (a returning player is sent the whole command history like this): the relay cuts a host above 400 a second.
            for (int i = 0; i < 900; i++) Host.Request("ready", i % 2 == 0 ? "0" : "1");   // the last one is "1"
            yield return Until(() => lobbies >= 900, "all 900 lines arrived", 30f);
            Assert.AreEqual(0, Relay.HostRateCuts, "the host stayed under the relay's limit");
            Assert.IsTrue(ana.Session.Lobby.seats[0].ready, "in order: the last line wins");
            Assert.IsNull(ana.EndedWith);
        }
    }
}
