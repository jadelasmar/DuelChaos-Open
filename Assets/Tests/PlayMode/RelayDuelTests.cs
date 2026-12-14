using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // Whole duels over the relay transport: every machine has its own engine, built from the start message, and DuelSync keeps them in step through the host.
    // A simple bot plays the seat of each machine; at the end every machine must hold the same state (the same message log, life points and cards).
    public abstract class RelayDuelBase : RelayRig
    {
        protected sealed class Machine
        {
            public NetSession Session;
            public DuelEngine Engine;
            public DuelSync Sync;
            public readonly List<string> Log = new List<string>();
            public int Applied;   // commands this machine has been given
            public int Seat => Session.MySeat;
        }

        protected readonly List<Machine> machines = new List<Machine>();
        protected bool oneVsOne;

        [SetUp]
        public void DuelSetUp() { machines.Clear(); oneVsOne = false; }

        protected Machine Wire(NetSession session)
        {
            var machine = new Machine { Session = session };
            machines.Add(machine);
            session.CommandReceived += _ => machine.Applied++;
            session.MatchStarted += match =>
            {
                Assert.IsTrue(DuelSetup.TryFromMatch(match, out var setup, out string error), error);
                machine.Engine = oneVsOne
                    ? DuelBuilder.MakeEngine(DuelMode.Normal, new DuelSetup(setup.Seats.Take(2)), match.seed)   // the lobby always seats four; two of them duel
                    : DuelBuilder.MakeEngine(DuelMode.Tag, setup, match.seed);
                machine.Engine.MessageSent += message => machine.Log.Add(message.ToString());
                machine.Sync = new DuelSync(session, call => { try { call(machine.Engine); } catch (InvalidOperationException) { } }, machine.Engine, machine.Seat);
                machine.Engine.Start();
                machine.Sync.Attach();
            };
            return machine;
        }

        protected IEnumerator StartDuel(bool oneOnOne)
        {
            oneVsOne = oneOnOne;
            JoinerCreated = player => Wire(player.Session);
            yield return OpenRoom();
            Wire(Host);
            yield return SeatJoiners("Ana", "Bo", "Cy");
            yield return ReadyAndStart();
            yield return Until(() => machines.All(m => m.Engine != null), "every machine built its engine");
        }

        protected static int Decider(DuelEngine e) => e.TurnOrder.ToList().IndexOf(e.PendingPrompt?.Seat ?? e.ActiveSeat);

        // The player at this machine's seat does something simple. (The engine refuses what is not allowed; the refusal is the same on every machine.)
        protected static void Act(Machine m, bool surrender)
        {
            var e = m.Engine;
            var seat = e.TurnOrder[m.Seat];
            if (surrender) { e.Surrender(seat.Team); return; }
            var prompt = e.PendingPrompt;
            if (prompt != null)
            {
                switch (prompt.Type)
                {
                    case PromptType.YesNo: e.AnswerYesNo(false); break;
                    case PromptType.ChooseOption: e.AnswerOption(0); break;
                    case PromptType.ChoosePosition: e.AnswerPosition(Position.FaceUpAttack); break;
                    default: e.AnswerCards(Enumerable.Range(0, prompt.Min).ToArray()); break;
                }
                return;
            }
            if (e.CurrentPhase == Phase.Main1 || e.CurrentPhase == Phase.Main2)
            {
                var summon = seat.Hand.FirstOrDefault(c => c.Kind == CardKind.Monster && e.CheckNormalSummon(c) == null);
                if (summon != null) { e.NormalSummon(summon); return; }
                if (e.CurrentPhase == Phase.Main1 && e.CanGoToPhase(Phase.Battle, out _)) { e.GoToPhase(Phase.Battle); return; }
                e.GoToPhase(Phase.End);
                return;
            }
            if (e.CurrentPhase == Phase.Battle)
            {
                var foes = e.OpposingTeam(seat.Team).Monsters.ToList();
                foreach (var mine in seat.Team.Monsters)
                {
                    if (foes.Count == 0 && e.CheckDirectAttack(mine) == null) { e.DirectAttack(mine); return; }
                    var target = foes.FirstOrDefault(f => e.CheckAttack(mine, f) == null);
                    if (target != null) { e.Attack(mine, target); return; }
                }
                e.GoToPhase(Phase.End);
            }
        }

        protected IEnumerator Play(int commandsBeforeSurrender)
        {
            float end = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < end && !machines.All(m => m.Engine.IsOver))
            {
                foreach (var m in machines)
                {
                    if (m.Engine.IsOver || Decider(m.Engine) != m.Seat) continue;
                    Act(m, machines[0].Applied >= commandsBeforeSurrender);
                }
                yield return null;
            }
            yield return Until(() => machines.All(m => m.Engine.IsOver && m.Applied == machines[0].Applied), "every machine ended the duel on the same command");
        }

        protected static string State(Machine m)
        {
            var e = m.Engine;
            var text = new System.Text.StringBuilder();
            text.Append("over=").Append(e.IsOver).Append(" winner=").Append(e.Winner).Append(" turn=").Append(e.TurnNumber).Append('\n');
            foreach (var team in e.Teams) text.Append(team).Append(" LP ").Append(team.LifePoints).Append('\n');
            foreach (var seat in e.TurnOrder)
            {
                text.Append(seat.Label).Append(" hand ").Append(string.Join(",", seat.Hand.Select(c => c.Code))).Append(" gy ").Append(string.Join(",", seat.Graveyard.Select(c => c.Code)))
                    .Append(" field ").Append(string.Join(",", seat.MonsterZones.Select(c => c?.Code ?? "-"))).Append(" deck ").Append(seat.Deck.Count).Append('\n');
            }
            return text.ToString();
        }

        protected void AssertIdentical(int minimumMessages)
        {
            var reference = machines[0];
            Assert.GreaterOrEqual(reference.Log.Count, minimumMessages, "the duel really ran");
            for (int i = 1; i < machines.Count; i++)
            {
                CollectionAssert.AreEqual(reference.Log, machines[i].Log, "message log of machine " + i + " differs from the host's");
                Assert.AreEqual(State(reference), State(machines[i]), "state of machine " + i);
            }
        }
    }

    public class RelayDuelTests : RelayDuelBase
    {

        [UnityTest]
        public IEnumerator AFullOneVsOneDuelEndsWithTheSameEngineStateOnEveryMachine()
        {
            yield return StartDuel(true);
            yield return Play(50);
            AssertIdentical(60);
            Assert.AreEqual(2, machines[0].Engine.TurnOrder.Count);
            Assert.GreaterOrEqual(machines[0].Engine.TurnNumber, 4, "several turns were played");
        }

        [UnityTest]
        public IEnumerator APlayerWhoLeavesAndComesBackGetsTheWholeHistoryThroughTheRelayAndEndsInTheSameState()
        {
            yield return StartDuel(false);
            for (float end = Time.realtimeSinceStartup + 60f; machines[0].Applied < 15 && Time.realtimeSinceStartup < end;)
            {
                foreach (var m in machines) if (!m.Engine.IsOver && Decider(m.Engine) == m.Seat) Act(m, false);
                yield return null;
            }
            Assert.GreaterOrEqual(machines[0].Applied, 15);
            var ana = machines[1];
            ana.Session.Close();
            machines.Remove(ana);
            yield return Until(() => Host.Lobby.seats[1].away, "the host saw that Ana left");

            Machine back = null;
            JoinerCreated = player => back = Wire(player.Session);
            var rejoined = NewJoiner("Ana");
            yield return Until(() => back != null && back.Engine != null && back.Applied == machines[0].Applied, "Ana replayed the whole history");
            machines.Add(back);
            yield return Play(machines[0].Applied + 25);
            AssertIdentical(60);
            Assert.IsNull(rejoined.Failed);
        }

        [UnityTest]
        public IEnumerator TheHostLeavingInTheMiddleOfADuelEndsItForEveryJoinerWithHostLeft()
        {
            yield return StartDuel(false);
            for (int i = 0; i < 20; i++) { foreach (var m in machines) if (Decider(m.Engine) == m.Seat) Act(m, false); yield return null; }
            Host.Close();
            yield return Until(() => Joiners.All(j => j.EndedWith != null), "the joiners were told");
            Assert.IsTrue(Joiners.All(j => j.Failure == RelayFailure.HostLeft));
        }

        [UnityTest]
        public IEnumerator TheRelayGoingAwayInTheMiddleOfADuelEndsItForEveryoneWithTheRelayReasonAndTheMachinesWereInStepUntilThen()
        {
            yield return StartDuel(false);
            for (float end = Time.realtimeSinceStartup + 60f; machines[0].Applied < 12 && Time.realtimeSinceStartup < end;)
            {
                foreach (var m in machines) if (Decider(m.Engine) == m.Seat) Act(m, false);
                yield return null;
            }
            yield return Until(() => machines.All(m => m.Applied == machines[0].Applied), "all machines caught up");
            AssertIdentical(30);
            bool hostEnded = false;
            Host.Ended += _ => hostEnded = true;
            Relay.Crash();
            yield return Until(() => Joiners.All(j => j.EndedWith != null) && hostEnded, "everybody noticed");
            Assert.IsTrue(Joiners.All(j => j.Failure == RelayFailure.RelayUnavailable));
            Assert.AreEqual(RelayFailure.RelayUnavailable, Host.Failure);
        }

        [UnityTest]
        public IEnumerator AConnectionThatHasNotSaidHelloGetsNoGameLinesWhileTheDuelRuns()
        {
            yield return StartDuel(false);
            var ana = machines[1];
            ana.Session.Close();
            machines.Remove(ana);
            yield return Until(() => Host.Lobby.seats[1].away, "Ana's slot is free");

            // A silent connection takes the free slot: it never says hello, so the host must treat it as a stranger and not broadcast to it.
            var silent = new RelayConnection(Relay.Key, RelayConnection.KeepAlive, 90);
            var connecting = System.Threading.Tasks.Task.Run(() => silent.ConnectAsync(RelayWire.WebSocketUri(Relay.Url, "/rooms/" + HostCode + "/join")));
            yield return Until(() => connecting.IsCompleted, "the silent connection is in");
            Assert.IsFalse(connecting.IsFaulted, connecting.Exception?.GetBaseException().Message);
            yield return null;
            int before = machines[0].Applied;
            for (float end = Time.realtimeSinceStartup + 60f; machines[0].Applied < before + 1 && Time.realtimeSinceStartup < end;)
            {
                foreach (var m in machines) if (!m.Engine.IsOver && Decider(m.Engine) == m.Seat) Act(m, false);
                yield return null;
            }
            Assert.GreaterOrEqual(machines[0].Applied, before + 1, "the host played while the stranger was connected");   // (one command at least: with no summonable card in the hand its whole turn is one "End Phase", and then Ana, who left, is the one to decide)
            var got = new List<string>();
            while (silent.TryReceive(out string line)) got.Add(line);
            silent.Close();
            Assert.IsFalse(got.Any(l => l.StartsWith("do|") || l.StartsWith("lobby|")), "the stranger was sent: " + string.Join(" / ", got.Select(l => l.Substring(0, Math.Min(12, l.Length)))));
        }

        // ---- unparked (Part 3) ----
        [UnityTest]
        public IEnumerator AFullTwoVsTwoDuelEndsWithTheSameEngineStateOnEveryMachine()
        {
            yield return StartDuel(false);
            yield return Play(60);
            Assert.AreEqual(4, machines.Count);
            AssertIdentical(80);
            Assert.GreaterOrEqual(machines[0].Engine.TurnNumber, 6, "several turns were played");
            Assert.IsNotNull(machines[0].Engine.Winner, "the duel ended with a winner");
            Assert.Greater(Relay.BroadcastFrames, 20, "the duel's commands went out as broadcasts");
        }

    }
}
