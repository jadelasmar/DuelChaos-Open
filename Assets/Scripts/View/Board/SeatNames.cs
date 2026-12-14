using System;
using System.Collections.Generic;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // How the screen names the players: a team as "Player 1" (1v1) or "Team 1" (2v2), a player as "Player 1" or "1A · Jad" (the seat label and the deck they play).
    internal sealed class SeatNames
    {
        private readonly Func<bool> isTag;
        private readonly Dictionary<Seat, string> deckNames = new Dictionary<Seat, string>();   // 2v2 duel: the deck each player plays
        private readonly Dictionary<Seat, (string player, string deck)> turnNames = new Dictionary<Seat, (string, string)>();   // every duel: the turn box's names

        public SeatNames(Func<bool> isTag) => this.isTag = isTag;

        // A 2v2 duel remembers which deck each player plays, for their name on the screen ("1A · Jad"). The 2v2 test lab has no decks: a player is
        // only "1A" there.
        public void Assign(IDuelState engine, DuelSetup setup, DuelMode mode)
        {
            deckNames.Clear();
            turnNames.Clear();
            if (setup == null) return;
            for (int i = 0; i < engine.TurnOrder.Count && i < setup.Seats.Count; i++)
            {
                turnNames[engine.TurnOrder[i]] = (setup.Seats[i].Player, setup.Seats[i].Name);
                if (mode == DuelMode.Tag) deckNames[engine.TurnOrder[i]] = setup.Seats[i].Name;
            }
        }

        // Whose turn it is, for the turn box: the player's own name, else the deck they play, else what the screen calls them ("Player 2", "1B").
        // (A name can come from another machine: a "<" would start a rich-text tag in the TMP label, so it is dropped.)
        public string TurnName(Seat seat)
        {
            if (turnNames.TryGetValue(seat, out var names))
            {
                string player = Clean(names.player), deck = Clean(names.deck);
                if (player != "") return player;
                if (deck != "") return deck;
            }
            return OfSeat(seat);
        }

        private static string Clean(string name) => (name ?? "").Replace("<", "").Trim();

        private static int PlayerNumber(Seat seat) => seat.Team.Index + 1;

        // A team as the screen names it: "Player 1" in 1v1 (a team is one player), "Team 1" in 2v2.
        public string OfTeam(Team team) => isTag() ? $"Team {team.Index + 1}" : $"Player {team.Index + 1}";

        // A player as the screen names it (log lines, questions, the Card Lab). 1v1: "Player 1". 2v2: the seat label and the deck
        // they play, "1A · Jad"; in the 2v2 test lab, which has no decks, only the label.
        public string OfSeat(Seat seat)
        {
            if (!isTag()) return $"Player {PlayerNumber(seat)}";
            return deckNames.TryGetValue(seat, out string deck) ? $"{seat.Label} · {deck}" : seat.Label;
        }
    }
}
