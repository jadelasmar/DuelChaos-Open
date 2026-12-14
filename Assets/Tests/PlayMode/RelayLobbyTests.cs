using System.Collections;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // The same lobby, deck and version checks as LanLoopbackTests, but every connection goes through the (fake) relay: LanHandshake, LanDeckCheck and the
    // build and catalogue checks run unchanged on top of the relay transport.
    public class RelayLobbyTests : RelayRig
    {
        [UnityTest]
        public IEnumerator TheHostGetsARoomCodeAndThreeFriendsFillTheLobbyWithTheirOwnNames()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo", "Cy");
            yield return Until(() => Host.Lobby.Count == 4 && Joiners.All(j => j.Session.Lobby.Count == 4), "four seated, everywhere");
            Assert.AreEqual("Ana", Host.Lobby.seats[1].name);
            Assert.AreEqual("Cy", Joiners[0].Session.Lobby.seats[3].name);
            Assert.AreEqual(HostCode, Host.RoomCode);
        }

        [UnityTest]
        public IEnumerator DecksAreCheckedByTheHostAndAnInvalidOneIsRefusedOnlyForThatPlayer()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo");
            var ana = Joiners[0];
            ana.Session.Request("deck", DeckMessage("Ana's own", 2));
            yield return Until(() => Host.Lobby.seats[1].deckName == "Ana's own", "the host took Ana's deck");
            var tooSmall = DeckWire.Encode("Tiny", CardFactory.PlayableStarterDecks()[0].main.Take(12).ToList(), new System.Collections.Generic.List<string>());
            ana.Session.Request("deck", tooSmall);
            yield return Until(() => ana.DeckRefusal != null, "Ana was told why");
            StringAssert.Contains("minimum is 40", ana.DeckRefusal);
            Assert.IsNull(Joiners[1].DeckRefusal, "nobody else is told");
            Assert.AreEqual("Ana's own", Host.Lobby.seats[1].deckName, "the chair keeps its deck");
        }

        [UnityTest]
        public IEnumerator AJoinerWithAnotherCardSetOrBuildIsRefusedWithThePlainReasonAndTakesNoChair()
        {
            yield return OpenRoom();
            var oddSet = NewJoiner("OddSet", fingerprint: "0000000000000000");
            yield return Until(() => oddSet.Failed != null, "refused for the card set");
            StringAssert.Contains("different card set", oddSet.Failed.ToLowerInvariant());
            var oddBuild = NewJoiner("OddBuild", build: "0000000000000000");
            yield return Until(() => oddBuild.Failed != null, "refused for the build");
            Assert.AreEqual(LanHandshake.OtherBuildRefusal, oddBuild.Failed);
            Assert.IsFalse(oddSet.GotLobby || oddBuild.GotLobby);
            yield return null;
            Assert.AreEqual(1, Host.Lobby.Count, "only the host sits there");
            var fine = NewJoiner("Fine");
            yield return Until(() => fine.GotLobby, "a joiner of this build still gets in");
        }

        [UnityTest]
        public IEnumerator AHostOfAnotherBuildRefusesAnHonestJoiner()
        {
            yield return OpenRoom();
            Host.Build = "ffffffffffffffff";
            var joiner = NewJoiner("Honest");
            yield return Until(() => joiner.Failed != null, "refused");
            Assert.AreEqual(LanHandshake.OtherBuildRefusal, joiner.Failed);
        }

        [UnityTest]
        public IEnumerator AJoinerWhoLeavesInTheLobbyFreesTheChairForTheNextOne()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo");
            Joiners[0].Session.Close();
            yield return Until(() => !Host.Lobby.seats[1].taken, "the host noticed that Ana left");
            yield return Until(() => Joiners[1].Session.Lobby.Count == 2, "Bo sees it");
            var dee = NewJoiner("Dee");
            yield return Until(() => dee.GotLobby, "Dee is in");
            Assert.AreEqual("Dee", Host.Lobby.seats[1].name, "Dee sits in the freed chair");
        }

        [UnityTest]
        public IEnumerator TheHostLeavingTellsEveryJoinerThatTheHostLeft()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo");
            Host.Close();
            yield return Until(() => Joiners.All(j => j.EndedWith != null), "both joiners were told");
            foreach (var j in Joiners)
            {
                Assert.AreEqual(RelayFailure.HostLeft, j.Failure);
                Assert.AreEqual(RelayText.For(RelayFailure.HostLeft), j.EndedWith);
            }
        }

        [UnityTest]
        public IEnumerator ALateJoinerAfterTheStartIsRefusedAndAPlayerWhoLeftComesBackToTheSameChair()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo", "Cy");
            yield return ReadyAndStart();
            var late = NewJoiner("Late");
            yield return Until(() => late.Failed != null, "Late was refused");
            Assert.AreEqual(0, Host.Lobby.seats.Count(s => s.name == "Late"));

            var first = Joiners[0].Match;
            Joiners[0].Session.Close();
            yield return Until(() => Host.Lobby.seats[1].away, "Ana is away");
            yield return null;
            var back = NewJoiner("Ana");
            yield return Until(() => back.Match != null, "Ana got the start message again");
            Assert.AreEqual(first.seed, back.Match.seed, "same seed: a replayed duel is the same duel");
            Assert.IsFalse(Host.Lobby.seats[1].away);
        }

        [UnityTest]
        public IEnumerator ALineOverTheClientLimitDropsThatJoinerAndNobodyElse()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo");
            Joiners[0].Session.Request("deck", new string('x', 5000));   // a client's line may be 4096 bytes at most
            yield return Until(() => !Host.Lobby.seats[1].taken, "Ana was dropped");
            Assert.IsTrue(Host.Lobby.seats[2].taken, "Bo is still in");
            Assert.IsNull(Joiners[1].EndedWith);
            yield return Until(() => Joiners[0].EndedWith != null, "Ana's connection was closed by the host");
        }
    }
}
