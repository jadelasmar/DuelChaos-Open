#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // Stop 4c: a surrender in a lockstep duel (the fake relay), from any chair, in a 1v1 and a 2v2 game. A player may give up at any time: not only when the engine waits
    // for their decision. Before 4c only the player whose decision it was got through, so on every other machine "Yes" did nothing at all.
    public class RelaySurrenderTests : RelayDuelBase
    {
        private IEnumerator Start(int chairs)
        {
            oneVsOne = chairs == 2;
            JoinerCreated = player => Wire(player.Session);
            yield return OpenRoom(null, chairs);
            Wire(Host);
            yield return SeatJoiners(chairs == 2 ? new[] { "Ana" } : new[] { "Ana", "Bo", "Cy" });
            yield return ReadyAndStart();
            yield return Until(() => machines.All(m => m.Engine != null), "every machine built its engine");
        }

        [UnityTest]
        public IEnumerator AnySeatCanSurrenderAndTheDuelEndsOnEveryMachineWithTheOtherTeamWinning([Values(2, 4)] int chairs, [Values(0, 1, 2, 3)] int chair)
        {
            if (chair >= chairs) Assert.Ignore("no such chair");
            yield return Start(chairs);
            var me = machines.First(m => m.Seat == chair);
            Assert.AreEqual(chair == 0, Decider(me.Engine) == me.Seat, "chair 0 starts; every other chair is NOT the one that must decide");
            var team = me.Engine.TurnOrder[chair].Team;

            me.Engine.Surrender(team);   // what the Yes button does on that machine

            yield return Until(() => machines.All(m => m.Engine.IsOver && m.Applied == machines[0].Applied), "every machine ended the duel");
            Assert.AreEqual(1, machines[0].Applied, "one command went round");
            foreach (var m in machines)
                Assert.AreEqual(m.Engine.OpposingTeam(m.Engine.TurnOrder[chair].Team), m.Engine.Winner, "the other team won on machine " + m.Seat);
            AssertIdentical(1);
        }

        [UnityTest]
        public IEnumerator ASeatCannotSurrenderForTheOtherTeam()
        {
            yield return Start(2);
            var ana = machines.First(m => m.Seat == 1);
            ana.Engine.Surrender(ana.Engine.TurnOrder[0].Team);   // Ana tries to end the duel as the host's team
            for (int i = 0; i < 90; i++) yield return null;
            Assert.IsTrue(machines.All(m => !m.Engine.IsOver), "the host's team did not give up");
        }
    }
}
#endif
