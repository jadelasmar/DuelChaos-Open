using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // One seat's deck as the duel plays it: card codes, copied from the deck at the moment the duel was asked for.
    public sealed class SeatDeck
    {
        public string Id = "", Name = "";   // Name = the deck's name
        public string Player = "";          // the player's own name (a LAN or online game); empty on one screen
        public List<string> Main = new List<string>(), Extra = new List<string>();

        public static SeatDeck From(SavedDeck deck) => new SeatDeck { Id = deck.id, Name = deck.name, Main = new List<string>(deck.main), Extra = new List<string>(deck.extra) };

        public SeatDeck Copy() => new SeatDeck { Id = Id, Name = Name, Player = Player, Main = new List<string>(Main), Extra = new List<string>(Extra) };
    }

    // A duel was asked for with a deck that cannot be played (or with no deck at all).
    public sealed class DeckRefusedException : InvalidOperationException
    {
        public DeckRefusedException(string message) : base(message) { }
    }

    // The decks of a duel, one per seat in turn order (1v1: player 1, player 2; 2v2: 1A, 2A, 1B, 2B), as card-code lists. The way to make one that is known
    // to be playable is TryFromMatch (the LAN or online start message). The constructor does not check anything, so DuelBuilder checks again before an engine exists.
    public sealed class DuelSetup
    {
        private readonly List<SeatDeck> seats;

        public DuelSetup(IEnumerable<SeatDeck> seats) { this.seats = seats.ToList(); }

        public IReadOnlyList<SeatDeck> Seats => seats;

        public static string SeatLabel(int seatCount, int index) => seatCount == 2 ? $"Player {index + 1}" : $"{index % 2 + 1}{(char)('A' + index / 2)}";

        // The LAN's start message: two or four decks as code lists (DeckWire), in chair order. Every deck goes through the same check a client's deck message gets
        // (LanDeckCheck), so a machine builds its duel only from lists that can be played, and says which chair's deck cannot.
        public static bool TryFromMatch(MatchSetup match, out DuelSetup setup, out string error)
        {
            setup = null;
            if (match == null || match.decks == null) { error = "There is no match to start."; return false; }
            if (match.decks.Length != 2 && match.decks.Length != LobbyState.Seats) { error = $"A LAN match has 2 or {LobbyState.Seats} seats, not {match.decks.Length}."; return false; }
            var decks = new List<SeatDeck>();
            for (int i = 0; i < match.decks.Length; i++)
            {
                if (!LanDeckCheck.TryAccept(match.decks[i], out var deck, out string refusal))
                {
                    error = $"{SeatLabel(match.decks.Length, i)}: {refusal}";
                    return false;
                }
                deck.Player = match.names != null && i < match.names.Length ? match.names[i] ?? "" : "";
                decks.Add(deck);
            }
            setup = new DuelSetup(decks);
            error = "";
            return true;
        }

        // The LAN host's Start: the start message made from the lobby's code lists, or why it cannot be started. The host trusts nothing here either: the lists are
        // checked again as they are put on the wire.
        public static bool TryFromLobby(LobbyState lobby, int seed, out MatchSetup match, out string error)
        {
            match = new MatchSetup { decks = new string[lobby.chairs], names = new string[lobby.chairs], seed = seed };
            for (int i = 0; i < lobby.chairs; i++)
            {
                var seat = lobby.seats[i];
                if (seat.deck == null) { match = null; error = $"{SeatLabel(lobby.chairs, i)}: there is no deck that can be played."; return false; }
                match.decks[i] = DeckWire.Encode(seat.deckName, seat.deck.Main, seat.deck.Extra);
                match.names[i] = seat.name;
            }
            if (TryFromMatch(match, out _, out error)) return true;
            match = null;
            return false;
        }

        private static string FirstProblem(SeatDeck seat, string label)
        {
            var problems = DeckValidator.Validate(seat.Main, seat.Extra, DeckCatalog.NameOf);
            return problems.Count == 0 ? null : $"{label}: the deck \"{seat.Name}\" cannot be played. {problems[0]}";
        }

        // The rule problems of every seat, one line for each seat that has any. Empty = every deck can be played.
        public List<string> Problems()
        {
            var lines = new List<string>();
            for (int i = 0; i < seats.Count; i++)
            {
                string problem = FirstProblem(seats[i], SeatLabel(seats.Count, i));
                if (problem != null) lines.Add(problem);
            }
            return lines;
        }

        public List<Card> MainCards(int seat) => seats[seat].Main.Select(CardFactory.FromCode).ToList();
        public List<Card> ExtraCards(int seat) => seats[seat].Extra.Select(CardFactory.FromCode).ToList();
    }

    // The one place a duel's engine is made from decks. Every way into a duel (a LAN or online game, the Card Labs) ends here, and no engine is made
    // from a deck that breaks the deck rules. The Card Labs have no decks at all: they start empty on purpose and the picker adds any card.
    public static class DuelBuilder
    {
        // The decks a duel in this mode will use, or the reason it cannot start. pending = the decks the LAN or online lobby made (the host's start message).
        public static bool TryResolve(DuelMode mode, DuelSetup pending, out DuelSetup setup, out string error)
        {
            setup = null;
            error = "";
            if (mode == DuelMode.Test || mode == DuelMode.TagTest) return true;
            if (pending == null) { error = "The host's decks did not arrive."; return false; }
            int expected = mode == DuelMode.Normal ? 2 : 4;
            if (pending.Seats.Count != expected) { error = $"This duel needs {expected} seats, not {pending.Seats.Count}."; return false; }
            var problems = pending.Problems();
            if (problems.Count > 0) { error = problems[0]; return false; }
            setup = pending;
            return true;
        }

        // 1v1 = 2 teams x 1 seat. 2v2 = 2 teams x 2 seats in the turn order 1A, 2A, 1B, 2B, so team 1 is 1A + 1B and team 2 is 2A + 2B. Every duel keeps the rule of 40.
        public static DuelEngine MakeEngine(DuelMode mode, DuelSetup setup, int seed)
        {
            if (mode == DuelMode.Test)
                return new DuelEngine(new[] { new[] { new List<Card>() }, new[] { new List<Card>() } }, DuelController.StartingLifePoints, seed, 0, 0, true,
                                      new[] { new[] { new List<Card>() }, new[] { new List<Card>() } });
            if (mode == DuelMode.TagTest)
                return new DuelEngine(new[] { new[] { new List<Card>(), new List<Card>() }, new[] { new List<Card>(), new List<Card>() } }, DuelController.StartingLifePointsTag, seed, 0, 0, true,
                                      new[] { new[] { new List<Card>(), new List<Card>() }, new[] { new List<Card>(), new List<Card>() } });
            if (setup == null) throw new DeckRefusedException("No decks were chosen for this duel.");
            var problems = setup.Problems();
            if (problems.Count > 0) throw new DeckRefusedException(problems[0]);
            int expected = mode == DuelMode.Normal ? 2 : 4;
            if (setup.Seats.Count != expected) throw new DeckRefusedException($"This duel needs {expected} seats, not {setup.Seats.Count}.");

            if (mode == DuelMode.Normal)
                return new DuelEngine(new[] { new[] { setup.MainCards(0) }, new[] { setup.MainCards(1) } }, DuelController.StartingLifePoints, seed, 0, DuelEngine.MinDeckSize, false,
                                      new[] { new[] { setup.ExtraCards(0) }, new[] { setup.ExtraCards(1) } });
            var decks = new[] { new[] { setup.MainCards(0), setup.MainCards(2) }, new[] { setup.MainCards(1), setup.MainCards(3) } };
            var extras = new[] { new[] { setup.ExtraCards(0), setup.ExtraCards(2) }, new[] { setup.ExtraCards(1), setup.ExtraCards(3) } };
            return new DuelEngine(decks, DuelController.StartingLifePointsTag, seed, 0, DuelEngine.MinDeckSize, false, extras);
        }
    }
}
