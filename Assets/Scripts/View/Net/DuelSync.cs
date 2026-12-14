using System;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // Keeps the duels of a LAN game identical (lockstep).
    //   Every machine builds the SAME engine: same decks, same seed. The engine is deterministic, so the same actions in the same order give
    //   the same duel everywhere.
    //   An action a player takes is not run on their machine. The engine's Intercept hook turns it into a small command (method name + card
    //   numbers), the host checks that the sender is the player who must decide, and sends it to everybody, the sender and the host included.
    //   Every machine then runs the command on its own engine. (Refusals are the same everywhere too, so the machines cannot drift apart.)
    // Cards are named by their number in the decks at the start: seats in turn order, each Deck from top to bottom, before the first shuffle.
    public class DuelSync
    {
        // One action on the wire (JSON): the fields of a DuelCommand, which holds what they mean and runs them. ids = card numbers (or, for an answer, the chosen
        // indices); n = a phase / option / flag / team number.
        [Serializable]
        private class Wire
        {
            public string op; public int[] ids = new int[0]; public int n;
            public static string Of(DuelCommand c) => JsonUtility.ToJson(new Wire { op = c.Op, ids = c.Ids, n = c.N });
            public DuelCommand ToCommand() => new DuelCommand { Op = op ?? "", Ids = ids ?? new int[0], N = n };
        }

        private const float AnswerTimeout = 3f;   // seconds to wait for the echo of our own command before we may send another

        private readonly NetSession session;
        private readonly Action<Action<DuelEngine>> run;
        private readonly DuelEngine engine;
        private readonly int localSeat;                       // turn-order place of the player at this screen
        private readonly CardNumbers numbers;
        private bool replaying;

        // Every command this machine has run, refused or not, in the order it ran (the replay recorder listens).
        public event Action<DuelCommand> Executed;
        private float waitingSince = -1f;                     // we sent a command and its echo has not come back yet

        // Call this before Engine.Start(): the cards are numbered from the full, unshuffled Decks.
        public DuelSync(NetSession session, DuelController duel, DuelEngine engine, int localSeat) : this(session, duel.SendLive, engine, localSeat) { }

        // run = how a received command reaches the engine (the controller refuses with a toast; a test runs it directly).
        public DuelSync(NetSession session, Action<Action<DuelEngine>> run, DuelEngine engine, int localSeat)
        {
            this.session = session;
            this.run = run;
            this.engine = engine;
            this.localSeat = localSeat;
            numbers = new CardNumbers(engine);
        }

        // Call this after Engine.Start() (the opening draw runs on every machine by itself).
        public void Attach()
        {
            engine.Intercept = Intercept;
            session.MayAct = seat => seat == Decider();
            session.MayAlways = MayGiveUp;
            session.DuelIsOver = () => engine.IsOver;
            session.CommandReceived += Run;
        }

        // The duel is over and the players go back to the room: this machine's engine stops taking commands, and the session no longer asks it anything.
        public void Detach()
        {
            engine.Intercept = null;
            session.CommandReceived -= Run;
            session.MayAct = null;
            session.MayAlways = null;
            session.DuelIsOver = null;
        }

        // The seat that must act now: the one with the open question, otherwise the player whose turn it is.
        private int Decider() => engine.TurnOrder.ToList().IndexOf(engine.PendingPrompt?.Seat ?? engine.ActiveSeat);

        // ---------------------------------------------------------------- sending

        private bool Intercept(string op, object[] args)
        {
            if (replaying) return false;   // a received command is running: let the engine do it
            if (op == "Surrender")
            {
                // A team may give up at any time, not only when the engine waits for this seat (and not for the other team).
                if (engine.IsOver || (Team)args[0] != engine.TurnOrder[localSeat].Team) return true;
            }
            else
            {
                if (waitingSince >= 0 && Time.unscaledTime - waitingSince < AnswerTimeout) return true;   // our last command is still on its way
                if (Decider() != localSeat) return true;   // not our decision: ignore the click
            }

            var command = DuelCommand.From(op, args, numbers);
            if (!session.IsHost) waitingSince = Time.unscaledTime;
            session.SendCommand(Wire.Of(command));
            return true;
        }

        // The host's check for a command from a seat that does not have to decide: only a surrender of that seat's own team.
        private bool MayGiveUp(int seat, string json)
        {
            var command = JsonUtility.FromJson<Wire>(json);
            return command != null && command.op == "Surrender" && seat >= 0 && seat < engine.TurnOrder.Count && command.n >= 0 && command.n < engine.Teams.Count
                && engine.TurnOrder[seat].Team == engine.Teams[command.n];
        }

        // ---------------------------------------------------------------- running

        // A command came from the host (or, on the host, was just accepted). Runs it on this machine's engine.
        private void Run(string json)
        {
            waitingSince = -1f;
            var command = JsonUtility.FromJson<Wire>(json)?.ToCommand();
            if (command == null) return;
            run(_ =>
            {
                replaying = true;
                try { command.Apply(engine, numbers); }
                finally { replaying = false; Executed?.Invoke(command); }
            });
        }
    }
}
