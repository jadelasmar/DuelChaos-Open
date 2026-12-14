#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // Stop 5a: Play again over the fake relay. The duel ends, every player goes back to the room on the SAME session (same objects, same chairs and names, same room
    // code), the host starts again, and the new duel is a clean one: a new seed and the same hands on every machine. A player who left at the end screen is an empty chair;
    // when the host leaves everybody is told.
    public class RelayPlayAgainTests : RelayDuelBase
    {
        private int resets;

        private IEnumerator Start(int chairs)
        {
            oneVsOne = chairs == 2;
            resets = 0;
            JoinerCreated = player => { Wire(player.Session); player.Session.RoundReset += OnReset; };
            yield return OpenRoom(null, chairs);
            Wire(Host);
            Host.RoundReset += OnReset;
            yield return SeatJoiners(chairs == 2 ? new[] { "Ana" } : new[] { "Ana", "Bo", "Cy" });
            yield return ReadyAndStart();
            yield return Until(() => machines.All(m => m.Engine != null), "every machine built its engine");
        }

        // (the test machine's own part of Play again: its old sync stops taking commands)
        private void OnReset()
        {
            resets++;
            foreach (var m in machines) m.Sync?.Detach();
        }

        private static string Hands(Machine m) =>
            string.Join(" | ", m.Engine.TurnOrder.Select(seat => string.Join(",", seat.Hand.Select(c => c.Code))));

        private IEnumerator SurrenderAndWait(int chair)
        {
            var me = machines.First(m => m.Seat == chair);
            me.Engine.Surrender(me.Engine.TurnOrder[chair].Team);
            yield return Until(() => machines.All(m => m.Engine.IsOver), "the duel ended everywhere");
        }

        private IEnumerator ReadyAndStartAgain()
        {
            foreach (var j in Joiners) j.Session.Request("ready", "1");
            Host.Request("ready", "1");
            yield return Until(() => Host.Lobby.WhyNotStart() == "", "everybody ready again");
            Assert.AreEqual("", Host.StartMatch());
        }

        [UnityTest]
        public IEnumerator PlayAgainTwiceInTheSameRoomGivesNewSeedsAndIdenticalHandsOnEveryMachine([Values(2, 4)] int chairs)
        {
            yield return Start(chairs);
            var sessions = machines.Select(m => m.Session).ToList();
            string code = HostCode;
            var names = Host.Lobby.seats.Select(s => s.name).ToList();
            var seeds = new System.Collections.Generic.List<int> { Joiners[0].Match.seed };
            var hands = new System.Collections.Generic.List<string> { Hands(machines[0]) };
            foreach (var m in machines) Assert.AreEqual(hands[0], Hands(m), "the first duel: the same hands everywhere");

            for (int round = 1; round <= 2; round++)
            {
                yield return SurrenderAndWait(round == 1 ? 1 : 0);
                var oldEngines = machines.Select(m => m.Engine).ToList();
                // Round 1: the host asks. Round 2: a joiner asks (anybody may bring everybody back).
                Assert.IsTrue(round == 1 ? Host.PlayAgain() : Joiners[0].Session.PlayAgain());
                yield return Until(() => resets == machines.Count && machines.All(m => !m.Session.Started), "every machine is back in the room");

                CollectionAssert.AreEqual(sessions, machines.Select(m => m.Session).ToList(), "the very same session objects: nobody reconnected");
                Assert.AreEqual(code, Host.RoomCode, "the room code is the same");
                CollectionAssert.AreEqual(names, Host.Lobby.seats.Select(s => s.name).ToList(), "the same names in the same chairs");
                Assert.AreEqual(chairs, Host.Lobby.chairs);
                Assert.IsTrue(Host.Lobby.seats.Take(chairs).All(s => s.taken && !s.ready), "everybody seated and nobody ready");
                yield return Until(() => Joiners.All(j => j.Session.Lobby.seats.Take(chairs).All(s => s.taken && !s.ready)), "the joiners see the same room");
                resets = 0;

                yield return ReadyAndStartAgain();
                yield return Until(() => machines.Select((m, i) => m.Engine != null && !ReferenceEquals(m.Engine, oldEngines[i]) && !m.Engine.IsOver).All(x => x), "every machine built a NEW engine");
                yield return Until(() => Joiners.All(j => j.Match != null && j.Match.seed != seeds.Last()), "the joiners got a new seed");
                seeds.Add(Joiners[0].Match.seed);
                string newHands = Hands(machines[0]);
                foreach (var m in machines) Assert.AreEqual(newHands, Hands(m), $"duel {round + 1}: the same hands on every machine");
                Assert.AreNotEqual(hands.Last(), newHands, "a new shuffle");
                hands.Add(newHands);
                Assert.IsFalse(machines.Any(m => m.Engine.IsOver), "a clean engine");
            }
            Assert.AreEqual(3, seeds.Distinct().Count());
        }

        [UnityTest]
        public IEnumerator APlayerWhoLeavesAtTheEndScreenIsAnEmptyChairAndTheOthersStay()
        {
            yield return Start(4);
            yield return SurrenderAndWait(0);
            var ana = machines.First(m => m.Seat == 1);
            ana.Session.Close();
            machines.Remove(ana);
            yield return Until(() => Host.Lobby.seats[1].away, "the host saw that Ana left");
            Assert.IsTrue(Host.PlayAgain(), "the others can still go back to the room");
            yield return Until(() => !Host.Lobby.seats[1].taken, "Ana's chair is empty");
            yield return Until(() => Joiners.Where(j => j.Session != ana.Session).All(j => !j.Session.Lobby.seats[1].taken && !j.Session.Started), "the others see it and are in the room");
            Assert.AreEqual(3, Host.Lobby.Count);
            StringAssert.Contains("Waiting for players", Host.Lobby.WhyNotStart());
            Assert.IsTrue(Host.Lobby.seats[0].taken && Host.Lobby.seats[2].taken && Host.Lobby.seats[3].taken, "the others kept their chairs");
        }

        [UnityTest]
        public IEnumerator TheHostLeavingAtTheEndScreenEndsItForEveryoneWithHostLeft()
        {
            yield return Start(2);
            yield return SurrenderAndWait(0);
            Host.Close();
            yield return Until(() => Joiners.All(j => j.EndedWith != null), "the joiner was told");
            Assert.IsTrue(Joiners.All(j => j.Failure == RelayFailure.HostLeft));
        }

        [UnityTest]
        public IEnumerator PlayAgainIsRefusedWhileTheDuelStillRuns()
        {
            yield return Start(2);
            Assert.IsFalse(Host.PlayAgain(), "the host cannot reset a running duel");
            Joiners[0].Session.PlayAgain();   // a joiner's request is ignored by the host the same way
            for (int i = 0; i < 60; i++) yield return null;
            Assert.IsTrue(machines.All(m => m.Session.Started && !m.Engine.IsOver));
            Assert.AreEqual(0, resets);
        }

        [UnityTest]
        public IEnumerator TheHostSwitchesBetweenOneVsOneAndTwoVsTwoOnlyWhenTheSeatedPlayersFit()
        {
            yield return Start(4);
            yield return SurrenderAndWait(0);
            Assert.IsTrue(Host.PlayAgain());
            yield return Until(() => resets == machines.Count, "back in the room");
            StringAssert.Contains("sits in chair", Host.SetChairs(2), "Bo and Cy sit in chairs 3 and 4");
            Assert.AreEqual(4, Host.Lobby.chairs);
            Joiners[1].Session.Close();   // Bo (chair 3) and Cy (chair 4) leave
            Joiners[2].Session.Close();
            yield return Until(() => !Host.Lobby.seats[2].taken && !Host.Lobby.seats[3].taken, "the chairs are free");
            Assert.AreEqual("", Host.SetChairs(2));
            Assert.AreEqual(2, Host.Lobby.chairs);
            yield return Until(() => Joiners[0].Session.Lobby.chairs == 2, "Ana sees a 1v1 room");
            Assert.AreEqual("", Host.SetChairs(4));
            Assert.AreEqual(4, Host.Lobby.chairs);
        }
    }
}
#endif
