using System;

namespace DuelChaos.View
{
    // One chair in the LAN lobby. Chair number = turn order of the duel: 0 = 1A (the host), 1 = 2A, 2 = 1B, 3 = 2B.
    // So Team 1 is chairs 0 + 2, Team 2 is chairs 1 + 3, and the host (chair 0) always goes first.
    [Serializable]
    public class LobbySeat
    {
        public bool taken, ready;
        public bool away;       // the player left during the duel: the chair stays reserved for the same name
        public int client;      // the network id of the player who sits here (changes with every new connection)
        public string name = "";
        // What the lobby shows of the player's deck. The host sets deckOk only for a deck it checked itself (LanDeckCheck).
        public string deckName = "", deckInfo = "";
        public bool deckOk;
        [NonSerialized] public SeatDeck deck;        // the card codes of the deck. Host only: they are not in the lobby that is sent, only in the start message.
        [NonSerialized] public string player = "";   // the id of the player's device (kept in the app): who owns this chair, even after a new connection. Host only, never sent.

        // The chair keeps its own copy of the deck, so nothing that changes the list later (a default deck, a message) can change this chair's deck.
        public void SetDeck(SeatDeck value)
        {
            deck = value.Copy();
            deckName = value.Name;
            deckInfo = $"{value.Main.Count} cards" + (value.Extra.Count > 0 ? $" + {value.Extra.Count} extra" : "");
            deckOk = true;
        }

        public void Clear()
        {
            taken = ready = away = deckOk = false;
            client = 0;
            name = deckName = deckInfo = player = "";
            deck = null;
        }
    }

    // Who sits where, with a deck and a ready mark. Plain data and rules (no network code), so it is easy to test.
    // The host owns the real copy and sends it to everybody as JSON after every change.
    [Serializable]
    public class LobbyState
    {
        public const int Seats = 4;
        public int chairs = Seats;   // how many chairs this game has: 4 = a 2v2 lobby, 2 = a 1v1 lobby (1A and 2A). Sent with the lobby; an older machine ignores it and an older host never sends it (4).
        public LobbySeat[] seats = { new LobbySeat(), new LobbySeat(), new LobbySeat(), new LobbySeat() };

        public int SeatOfClient(int client)
        {
            for (int i = 0; i < Seats; i++)
                if (seats[i].taken && !seats[i].away && seats[i].client == client) return i;
            return -1;
        }

        public int Count { get { int n = 0; foreach (var s in seats) if (s.taken) n++; return n; } }

        public int SeatOfDevice(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return -1;
            for (int i = 0; i < Seats; i++)
                if (seats[i].taken && seats[i].player == deviceId) return i;
            return -1;
        }

        // Gives a new player the first free chair (-1 = none).
        // A device that already owns a chair gets the SAME chair back with its new connection, whatever the old connection is doing (a phone that went
        // to sleep leaves a dead connection behind; the host may not have noticed yet). Once the duel has started, nobody else may come in; an old
        // client without a device id may still return by name.
        public int Join(int client, string name, SeatDeck[] decks, bool started, string deviceId = "")
        {
            int mine = SeatOfDevice(deviceId);
            if (mine >= 0)
            {
                seats[mine].away = false;
                seats[mine].client = client;
                seats[mine].name = name;
                if (!started) seats[mine].ready = false;
                return mine;
            }
            if (started)
            {
                for (int i = 0; i < Seats; i++)
                    if (seats[i].away && seats[i].name == name && string.IsNullOrEmpty(seats[i].player)) { seats[i].away = false; seats[i].client = client; return i; }
                return -1;
            }
            for (int i = 0; i < chairs; i++)
                if (!seats[i].taken)
                {
                    seats[i].taken = true;
                    seats[i].client = client;
                    seats[i].name = name;
                    seats[i].player = deviceId ?? "";
                    if (decks != null && decks.Length > 0) seats[i].SetDeck(decks[i % decks.Length]);   // (a game has no default decks: each player offers their own, see LanLobbyView)
                    return i;
                }
            return -1;
        }

        // Moves a player to a free chair. The host (chair 0) never moves. Moving takes the ready mark away.
        public bool Move(int client, int to)
        {
            int from = SeatOfClient(client);
            if (from <= 0 || to < 0 || to >= chairs || seats[to].taken) return false;
            seats[to].taken = true;
            seats[to].client = client;
            seats[to].name = seats[from].name;
            seats[to].player = seats[from].player;
            seats[to].deck = seats[from].deck;
            seats[to].deckName = seats[from].deckName;
            seats[to].deckInfo = seats[from].deckInfo;
            seats[to].deckOk = seats[from].deckOk;
            seats[from].Clear();
            return true;
        }

        // A deck the host has checked. A new deck cancels Ready: the others agreed to a game with the old one.
        public void SetDeck(int client, SeatDeck deck)
        {
            int seat = SeatOfClient(client);
            if (seat >= 0) { seats[seat].SetDeck(deck); seats[seat].ready = false; }
        }

        public void SetReady(int client, bool ready)
        {
            int seat = SeatOfClient(client);
            if (seat >= 0) seats[seat].ready = ready;
        }

        // Before the start the chair is simply freed. After the start it stays reserved (away) and the duel waits for that player.
        public void Leave(int client, bool started)
        {
            int seat = SeatOfClient(client);
            if (seat < 0) return;
            if (started) seats[seat].away = true; else seats[seat].Clear();
        }

        // Empty = the chairs may be changed to this many: the players seated now all fit (a two-chair game has only chairs 0 and 1).
        public string WhyNotChairs(int count)
        {
            if (count != 2 && count != Seats) return "A game has two or four chairs.";
            for (int i = count; i < Seats; i++)
                if (seats[i].taken) return $"{seats[i].name} sits in chair {i + 1}: ask them to move or leave first.";
            return "";
        }


        // Empty = the host may press Start. Otherwise the reason it cannot. (The host's question: the card codes are only on the host.)
        public string WhyNotStart()
        {
            if (Count < chairs) return $"Waiting for players ({Count}/{chairs} seated).";
            for (int i = 0; i < chairs; i++)
                if (!seats[i].deckOk || seats[i].deck == null) return $"{seats[i].name} has no deck that can be played.";
            for (int i = 0; i < chairs; i++)
                if (!seats[i].ready) return $"{seats[i].name} is not ready.";
            return "";
        }
    }

    // What the host sends when Start is pressed: the decks in turn order (chair 0..3) as DeckWire messages (name and card codes), the names, and the shuffle seed.
    // The first player is always chair 0 (the host, 1A), then the turn order 1A, 2A, 1B, 2B.
    [Serializable]
    public class MatchSetup
    {
        public string[] decks, names;
        public int seed;
    }
}
