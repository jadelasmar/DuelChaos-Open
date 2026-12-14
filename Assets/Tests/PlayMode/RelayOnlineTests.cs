using System.Collections;
using System.Linq;
using System.Net.Http;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // The online lobby over the (fake) relay: a 1v1 room from creating to the end, what each player is told when someone leaves, a limit removal, and the same
    // reasons against a relay that has not been updated (no /status, no 410, no K limit): the game works with the relay and without the new answers.
    public class RelayOnlineTests : RelayDuelBase
    {
        private IEnumerator StartOneVsOne()
        {
            oneVsOne = true;
            JoinerCreated = player => Wire(player.Session);
            yield return OpenRoom(chairs: 2);
            Wire(Host);
            yield return SeatJoiners("Ana");
            Joiners[0].Session.Request("deck", DeckMessage("Ana's deck", 2));
            Host.Request("deck", DeckMessage("Host's deck", 1));
            yield return Until(() => Host.Lobby.seats[1].deckName == "Ana's deck" && Host.Lobby.seats[0].deckName == "Host's deck", "both picked a deck");
            yield return ReadyAndStart();
            yield return Until(() => machines.All(m => m.Engine != null), "both machines built the duel");
        }

        [UnityTest]
        public IEnumerator AOneVsOneRoomNeedsTwoPlayersTheirDecksAreUsedAndTheDuelEndsWithTheSameStateOnBothMachines()
        {
            yield return StartOneVsOne();
            Assert.AreEqual(2, Host.Lobby.chairs);
            Assert.AreEqual(2, machines[0].Engine.TurnOrder.Count, "a 1v1 duel: two seats");
            Assert.AreEqual("Ana's deck", Host.Lobby.seats[1].deckName);
            Assert.IsNotNull(Joiners[0].Match);
            Assert.AreEqual(2, Joiners[0].Match.decks.Length);
            yield return Play(40);
            AssertIdentical(40);
            Assert.IsNotNull(machines[0].Engine.Winner);
            Assert.GreaterOrEqual(machines[0].Engine.TurnNumber, 3);
        }

        [UnityTest]
        public IEnumerator ALobbyWithTwoChairsDoesNotStartWithOnePlayerAndRefusesAThirdWithAPlainReason()
        {
            yield return OpenRoom(chairs: 2);
            Assert.AreEqual("Waiting for players (1/2 seated).", Host.Lobby.WhyNotStart());
            Host.Request("ready", "1");
            Assert.AreEqual("", Host.StartMatch(), "StartMatch does nothing while a chair is empty");
            Assert.IsFalse(Host.Started);
            yield return SeatJoiners("Ana");
            var third = NewJoiner("Bo");
            yield return Until(() => third.Failed != null, "the third player was refused");
            Assert.AreEqual("The game is full.", third.Failed);
            Assert.AreEqual(2, Host.Lobby.Count);
        }

        [UnityTest]
        public IEnumerator TheHostLeavingAOneVsOneDuelGivesTheJoinerAnEndScreenReasonAndAWayForward()
        {
            yield return StartOneVsOne();
            for (int i = 0; i < 20; i++) { foreach (var m in machines) if (Decider(m.Engine) == m.Seat) Act(m, false); yield return null; }
            Host.Close();
            yield return Until(() => Joiners[0].EndedWith != null, "the joiner was told");
            Assert.AreEqual(RelayFailure.HostLeft, Joiners[0].Failure);
            Assert.AreEqual("The host left the game.", Joiners[0].EndedWith);
            Assert.IsTrue(Joiners[0].Session.Involuntary, "not the player's choice: the end screen shows");
            StringAssert.Contains("host again", Joiners[0].Session.EndHelp);
            Assert.AreEqual(LinkState.Lost, Joiners[0].Session.Link);
            Assert.IsFalse(ReferenceEquals(NetSession.Current, Joiners[0].Session), "the closed session is no longer current");
        }

        [UnityTest]
        public IEnumerator AJoinerLeavingAOneVsOneDuelPausesItForTheHostWhoKeepsRunning()
        {
            yield return StartOneVsOne();
            Joiners[0].Session.Close();
            yield return Until(() => Host.Lobby.seats[1].away, "the host saw the joiner leave");
            Assert.IsFalse(Host.Involuntary, "the host's game goes on, waiting for the same player");
            Assert.AreEqual(LinkState.Connected, Host.Link);
            var back = NewJoiner("Ana");
            yield return Until(() => back.Match != null, "the same player comes back and gets the same start");
            Assert.IsFalse(Host.Lobby.seats[1].away);
        }

        [UnityTest]
        public IEnumerator ALimitRemovalTellsTheJoinerItWasRemovedForSendingTooMuch()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo");
            Joiners[0].Session.Request("deck", new string('x', 5000));
            yield return Until(() => Joiners[0].EndedWith != null || Joiners[0].Failed != null, "Ana was removed");
            Assert.AreEqual(RelayFailure.Removed, Joiners[0].Failure);
            StringAssert.Contains("removed you", Joiners[0].EndedWith ?? Joiners[0].Failed);
            Assert.IsNull(Joiners[1].EndedWith, "Bo is not disturbed");
        }

        [UnityTest]
        public IEnumerator ARoomThatHasNoHostYetIsTheHostLeftReason()
        {
            using (var http = new HttpClient())
            {
                http.DefaultRequestHeaders.Add("X-Relay-Key", Relay.Key);
                var task = http.PostAsync(Relay.Url + "/rooms", new StringContent(""));
                yield return Until(() => task.IsCompleted, "a room was created, but nobody hosts it");
                string body = task.Result.Content.ReadAsStringAsync().Result;
                string code = System.Text.RegularExpressions.Regex.Match(body, "\"code\":\"([A-Z0-9]+)\"").Groups[1].Value;
                var joiner = NewJoiner("Mo", code: code);
                yield return Until(() => joiner.Failed != null, "refused");
                Assert.AreEqual(RelayFailure.HostLeft, joiner.Failure);
            }
        }
    }

    // The same reasons against a relay that does not know /status, 410 or K<id> limit.
    public class RelayLegacyTests : RelayRig
    {
        [SetUp]
        public void Old() => Relay.Legacy = true;

        private IEnumerator Refused(Player p, RelayFailure expected)
        {
            yield return Until(() => p.Failed != null, "refused");
            Assert.AreEqual(expected, p.Failure, string.Join(" / ", Logs));
        }

        [UnityTest]
        public IEnumerator AnOldRelayStillGivesWrongKeyNoRoomAndRoomFull()
        {
            yield return OpenRoom();
            yield return Refused(NewJoiner("Mo", config: new RelayConfig(Relay.Url, "not-the-key")), RelayFailure.WrongKey);
            yield return Refused(NewJoiner("Mo2", code: "ZZZZZ"), RelayFailure.RoomNotFound);
            yield return SeatJoiners("Ana", "Bo", "Cy");
            yield return Refused(NewJoiner("Dee"), RelayFailure.RoomFull);
        }

        [UnityTest]
        public IEnumerator AnOldRelayDoesLobbyAndHostLeftAsBefore()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo");
            Host.Close();
            yield return Until(() => Joiners.All(j => j.EndedWith != null), "both were told");
            Assert.IsTrue(Joiners.All(j => j.Failure == RelayFailure.HostLeft));
        }

        [UnityTest]
        public IEnumerator AnOldRelayReportsALimitRemovalAsAClosedRoom()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo");
            Joiners[0].Session.Request("deck", new string('x', 5000));
            yield return Until(() => Joiners[0].EndedWith != null, "Ana was removed");
            Assert.AreEqual(RelayFailure.RoomClosed, Joiners[0].Failure, "the old relay sends 4003, as before");
        }
    }
}
