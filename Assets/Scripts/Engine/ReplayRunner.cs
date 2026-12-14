using System;
using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // Plays a ReplayLog: builds the same engine the duel had (same decks, same seed, same life points) and runs the recorded commands on it one at a time. Pure and
    // deterministic, so the engine tests use it to check that a duel plays out identically, and the viewer drives it at the pace of its screen.
    // The caller makes the cards (makeCard turns a card code into a new Card: the game reads cards.json, a test builds its own), connects to Engine.MessageSent if it
    // wants the messages, then calls Start() and Step().
    public sealed class ReplayRunner
    {
        private readonly ReplayLog log;
        private readonly CardNumbers numbers;
        private int next;

        public DuelEngine Engine { get; }
        public CardNumbers Numbers => numbers;
        public int Position => next;
        public int Count => log.Commands.Count;
        public bool Finished => next >= log.Commands.Count || Engine.IsOver;

        public ReplayRunner(ReplayLog log, Func<string, Card> makeCard)
        {
            this.log = log;
            var main = new List<List<Card>>();
            var extra = new List<List<Card>>();
            foreach (var seat in log.Seats)
            {
                main.Add(seat.Main.ConvertAll(code => makeCard(code)));
                extra.Add(seat.Extra.ConvertAll(code => makeCard(code)));
            }
            // The chairs are in turn order 1A, 2A, 1B, 2B, so team 1 = chairs 0 and 2, team 2 = chairs 1 and 3 (the same as DuelBuilder.MakeEngine).
            var decks = log.Tag ? new[] { new[] { main[0], main[2] }, new[] { main[1], main[3] } } : new[] { new[] { main[0] }, new[] { main[1] } };
            var extras = log.Tag ? new[] { new[] { extra[0], extra[2] }, new[] { extra[1], extra[3] } } : new[] { new[] { extra[0] }, new[] { extra[1] } };
            Engine = new DuelEngine(decks, log.LifePoints, log.Seed, 0, log.MinDeckSize, false, extras);
            numbers = new CardNumbers(Engine);   // before the first shuffle
            Engine.PhaseWindows = log.PhaseWindows;
        }

        // The duel begins (the opening draw runs by itself). Connect to Engine.MessageSent first.
        public void Start() => Engine.Start();

        // Runs the next command and returns it (null when there is none). A command the engine refuses stays refused, as it was in the duel: the engine's reason is in
        // `refusal`, empty when it was accepted.
        public DuelCommand Step(out string refusal)
        {
            refusal = "";
            if (next >= log.Commands.Count) return null;
            var command = log.Commands[next++];
            try { command.Apply(Engine, numbers); }
            catch (InvalidOperationException refused) { refusal = refused.Message; }
            return command;
        }

        // Runs every command that is left.
        public void RunToEnd()
        {
            while (!Finished) Step(out _);
        }
    }
}
