using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DuelChaos.View
{
    // The LAN connection of one player, on plain .NET TCP sockets (no Netcode: it gave temp-memory leaks and failed connections).
    // The host listens; every client connects to it. Messages are one text line each, "type|body" (the body is JSON for the lobby and the
    // match). Everything is polled in Update, so there are no threads and every event arrives on Unity's main thread.
    //   The first line of a client is the join message (LanHandshake: protocol version + card-set fingerprint); a deck is sent as card codes (DeckWire) and
    //   the host checks it (LanDeckCheck). Everything a client sends is untrusted: lines have a size limit, a peer has a rate limit, and a peer that breaks
    //   them is dropped.
    //   Host-authoritative: the host owns the LobbyState. A client only sends requests (seat / deck / ready); the host checks them,
    //   changes the lobby and sends the whole lobby back to everybody.
    // Created in code (Create), so nothing has to be added to the scene by hand.
    public class NetSession : MonoBehaviour
    {
        public const int DefaultPort = 27777;   // not 7777: the Unity editor of this project already listens there (see Docs/project-status.md, LAN lobby)
        public const string CannotReach = TcpClientTransport.CannotReach;

        // Limits on what a connection may send. A client's deck message is about 1.4 KB at most (DeckWire.MaxBodyChars); the host's start message to a client is
        // about 8 KB, so a line from the host may be longer than a line from a client.
        private const int MaxClientLine = 4096, MaxFirstLine = 1024, MaxHostLine = 65536;
        public const int MaxBytesPerPump = 65536;    // read this much from one connection in one frame; the rest waits for the next frame (TcpLink)
        private const int MaxLinesPerSecond = 100;       // a client's lobby actions and duel commands are a few a second at most
        private const int MaxPeers = 16, MaxNameChars = 24, MaxDeviceChars = 64;
        private const float FirstLineSeconds = 10f;      // a connection that has not said hello by then is closed

        public static NetSession Current;   // null when no LAN game is running
        public static string MenuMessage;   // shown on the mode picker after a return to the menu (host left, game ended ...)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
#if UNITY_EDITOR
            // A script reload while a host is running would orphan its socket (nothing can close it afterwards): close it just before.
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= TcpHostTransport.StopLast;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += TcpHostTransport.StopLast;
#endif
            TcpHostTransport.StopLast();
            Current = null;
            MenuMessage = null;
        }

        public LobbyState Lobby { get; private set; } = new LobbyState();
        public bool IsHost { get; private set; }
        public bool Started { get; private set; }
        public int MySeat => Lobby.SeatOfClient(IsHost ? 0 : myClient);

        public event Action Changed;                 // the lobby changed (also called on the host)
        public event Action GotLobby;                // a client received the lobby for the first time: it is in
        public event Action<string> ConnectFailed;   // a client could not connect (text = why)
        public event Action<MatchSetup> MatchStarted;
        public event Action<string> CommandReceived;   // a duel action (JSON) to run on this machine's engine, in the same order everywhere

        // Host: tells whether the player in this chair (turn-order place) is the one who must decide now. Set by DuelSync.
        public Func<int, bool> MayAct;
        public Func<int, string, bool> MayAlways;   // a command (seat, JSON) that is accepted from a seat that does not have to decide: giving up
        public Func<bool> DuelIsOver;               // set by DuelSync: this machine's engine has ended the duel (Play again is only for a finished duel)
        public event Action RoundReset;             // the duel is over and everybody goes back to the room: the same session, the same chairs (Play again)
        private int lastSeed;
        private MatchSetup startMessage;   // the start message as it was sent (decks, names, seed); the host keeps it so a player who comes back gets exactly the same
        private readonly List<string> history = new List<string>();   // host: every command of the duel, so a player who comes back can replay it

        // One open connection: the host has one per client, a client has one (to the host).
        private class Peer
        {
            public INetLink link;
            public int id;
            public bool hello;   // host side: the client has introduced itself and got a chair
            public float since, windowStart;   // host side: when it connected, and when the current second of its messages began
            public int windowCount;
        }

        private IHostTransport hostTransport;
        private IClientTransport clientTransport;
        private readonly List<Peer> peers = new List<Peer>();   // host: all clients
        private Peer server;                                   // client: the host
        private string myName = "", deviceId;
        private int myClient, nextId = 1;
        private bool gotLobby, dead, heardHost;
        private float helloDeadline;
        private readonly List<INetLink> accepted = new List<INetLink>();
        private readonly List<Peer> scratchPeers = new List<Peer>();   // reused every frame: an idle host makes no garbage
        private readonly List<string> readLines = new List<string>();

        // This device's id: made once, kept in the app's saved data. It is how the host knows a player again after a new connection (the IP and the
        // network id change; a phone's IP changes with every Wi-Fi switch).
        public static string DeviceId
        {
            get
            {
                string id = PlayerPrefs.GetString("DuelChaos.DeviceId", "");
                if (id == "") { id = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString("DuelChaos.DeviceId", id); PlayerPrefs.Save(); }
                return id;
            }
        }

        public static float HelloSeconds = 10f;   // how long a client waits for the host's first answer
        public string Fingerprint;                // the card-set fingerprint this session says it has (null: this build's; a test sets another)
        public string Build;                      // the build identity this session says it has (null: this build's; a test sets another)
        public int LinesSeen { get; private set; }   // lines handed to the game logic (a transport's own lines, such as the relay's keepalive, are not counted)
        public event Action<string> Ended;        // this session ended (Leave); text = why
        public bool ReloadOnLeave = true;         // a test turns the scene reload off
        public event Action<string> DeckRefused;  // the host refused the deck this player sent (text = why)

        private string MyDevice => deviceId ?? DeviceId;
        private string Print => Fingerprint ?? CatalogFingerprint.Current;
        private string OwnBuild => Build ?? BuildIdentity.Current;

        public static NetSession Create(string deviceId = null)
        {
            var session = new GameObject("LanSession").AddComponent<NetSession>();
            session.deviceId = deviceId;
            Current = session;
            PowerPolicy.Refresh();   // a phone that sleeps drops the connection
            return session;
        }

        // ---------------------------------------------------------------- start

        private LanDiscovery announcer;

        public int Port { get; private set; }   // the port the host really listens on (see TcpHostTransport.Start)

        // Listens on the wanted port, or on the next free one (up to 9 higher): "could not host" must never stop a game. The lobby shows the port that was really taken.
        public bool Host(int port, string playerName, int chairs = LobbyState.Seats)
        {
            IsHost = true;
            Lobby.chairs = chairs;
            Lobby.Join(0, Clean(playerName), NoDecks, false, MyDevice);   // the host always sits in 1A
            var tcp = new TcpHostTransport();
            if (!tcp.Start(port)) return false;
            hostTransport = tcp;
            Port = tcp.Port;
            announcer = gameObject.AddComponent<LanDiscovery>();
            announcer.Announce(() => $"DUELCHAOS|{Lobby.seats[0].name}|{Port}|{Lobby.Count}");
            Changed?.Invoke();
            return true;
        }

        private string joinTarget;   // LAN joiner: "ip:port" as it was tried, for the Details line of a failure

        public void Join(string ip, int port, string playerName)
        {
            myName = Clean(playerName);
            joinTarget = $"{ip}:{port}";
            clientTransport = new TcpClientTransport(ip, port);
        }

        // ---------------------------------------------------------------- online (the relay)

        public bool IsOnline => relayHost != null || relayClient != null;

        // For the lobby's small indicator. A LAN session is Connected once it has a lobby.
        public LinkState Link
        {
            get
            {
                if (dead) return LinkState.Lost;
                if (IsHost) return relayHost != null && RoomCode == null ? LinkState.Connecting : LinkState.Connected;
                return gotLobby ? LinkState.Connected : LinkState.Connecting;
            }
        }

        public string RoomCode { get; private set; }               // host: the code the friends type (null until the relay made the room)
        public RelayFailure Failure { get; private set; }          // why online play failed or ended (None while it works)
        public string FailureText => RelayText.For(Failure);
        public event Action<string> RoomOpened;                    // host: the room is ready (text = its code)
        public event Action<RelayFailure> OnlineFailed;            // host or joiner: online play could not start or has ended
        private RelayHostTransport relayHost;

        // Opens a room at the relay. The room code arrives later (RoomOpened, RoomCode): the network never blocks a frame. False = no relay address or key.
        public bool HostOnline(string playerName, RelayConfig? config = null, int chairs = LobbyState.Seats)
        {
            var settings = config ?? RelaySettings.Current;
            IsHost = true;
            Lobby.chairs = chairs;
            Lobby.Join(0, Clean(playerName), NoDecks, false, MyDevice);
            if (!settings.Complete) { FailOnline(RelayFailure.NotConfigured); return false; }
            relayHost = new RelayHostTransport(settings);
            hostTransport = relayHost;
            Changed?.Invoke();
            return true;
        }

        // Joins the room with this code. Success: GotLobby, as on a LAN. Failure: OnlineFailed with the reason (and ConnectFailed with its text).
        public bool JoinOnline(string roomCode, string playerName, RelayConfig? config = null)
        {
            var settings = config ?? RelaySettings.Current;
            myName = Clean(playerName);
            if (!settings.Complete) { FailOnline(RelayFailure.NotConfigured); return false; }
            relayClient = new RelayClientTransport(settings, roomCode);
            clientTransport = relayClient;
            return true;
        }

        private RelayClientTransport relayClient;

        private void FailOnline(RelayFailure why)
        {
            Failure = why;
            dead = true;
            OnlineFailed?.Invoke(why);
            if (!IsHost) ConnectFailed?.Invoke(RelayText.For(why));
        }

        // Host: the room opened, or the relay went away. True = the session is over.
        private bool CheckOnline()
        {
            if (relayHost == null) return false;
            if (RoomCode == null && relayHost.RoomCode != null) { RoomCode = relayHost.RoomCode; RoomOpened?.Invoke(RoomCode); }
            if (relayHost.Dead == null) return false;
            Failure = relayHost.Failure;
            bool wasOpen = RoomCode != null;
            dead = true;
            Debug.Log("Relay: " + RelayText.For(Failure));
            OnlineFailed?.Invoke(Failure);
            if (wasOpen) Lose(RelayText.For(Failure));   // mid-game: back to the menu with the reason, like a LAN host that ends the game
            return true;
        }

        // A chair has no deck until its player offers one (the lobby does it as soon as the room opens): no deck is built into the game. Only a test that drives
        // sessions without a lobby screen sets TestDecks, to have the chairs seated with decks.
        public static SeatDeck[] TestDecks;
        private static readonly SeatDeck[] None = new SeatDeck[0];
        private static SeatDeck[] NoDecks => TestDecks ?? None;

        // The shuffle seed of the next match, for a test that must play the same duel every run (a game uses the clock).
        public static int? TestSeed;

        private static string Clean(string name, int max = MaxNameChars)
        {
            name = name.Replace('\n', ' ').Replace('\r', ' ');
            return name.Length > max ? name.Substring(0, max) : name;
        }

        // ---------------------------------------------------------------- polling

        private void Update()
        {
            if (dead) return;
            if (IsHost)
            {
                if (hostTransport == null) return;
                AcceptNew();
                if (CheckOnline()) return;
                scratchPeers.Clear();
                scratchPeers.AddRange(peers);   // (a peer may be dropped while the others are served)
                for (int i = 0; i < scratchPeers.Count; i++) PumpHost(scratchPeers[i]);
            }
            else PumpClient();
        }

        private void AcceptNew()
        {
            accepted.Clear();
            hostTransport.Accept(accepted);
            foreach (var link in accepted)
            {
                if (peers.Count >= MaxPeers) { link.Close(); continue; }   // a flood of connections cannot fill the host
                peers.Add(new Peer { link = link, id = nextId++, since = Time.unscaledTime, windowStart = Time.unscaledTime });
            }
        }

        private static bool SendTo(Peer peer, string text) => peer.link.Send(text);

        // ---------------------------------------------------------------- host

        private void PumpHost(Peer peer)
        {
            var lines = readLines;
            lines.Clear();
            bool open = peer.link.Read(lines, peer.hello ? MaxClientLine : MaxFirstLine);
            if (!peer.hello && Time.unscaledTime - peer.since > FirstLineSeconds) { open = false; Debug.Log($"LAN: connection {peer.id} closed: no hello in {FirstLineSeconds} s"); }
            if (Time.unscaledTime - peer.windowStart >= 1f) { peer.windowStart = Time.unscaledTime; peer.windowCount = 0; }
            peer.windowCount += lines.Count;
            if (peer.windowCount > MaxLinesPerSecond)   // spam: nothing of it is looked at
            {
                Debug.Log($"LAN: connection {peer.id} closed: more than {MaxLinesPerSecond} messages in a second");
                Drop(peer, true);
                return;
            }
            foreach (var line in lines)
            {
                if (!peers.Contains(peer)) return;
                LinesSeen++;
                int bar = line.IndexOf('|');
                if (bar < 0) continue;
                HostLine(peer, line.Substring(0, bar), line.Substring(bar + 1));
            }
            if (!open && peers.Contains(peer))
            {
                Debug.Log($"LAN: connection {peer.id} closed (it left, or sent a line over the size limit)");
                Drop(peer);
            }
        }

        // The first line of a client is "hello2|<version>|<build identity>|<card-set fingerprint>|<device id>|<name>" (LanHandshake). A client of the old build sends "hello|..."
        // and is told to update; a different version or card set is refused with the reason. Then the client gets the first free chair; once the duel runs only
        // a player who left may return (the same device, or the same name).
        private void HostLine(Peer peer, string type, string body)
        {
            if (peer.hello)
            {
                if (type == "cmd") HostCommand(peer.id, body);
                else if (type == "again") PlayAgain();   // any player may bring everybody back to the room, once the duel is over
                else HostGets(peer.id, type, body);
                return;
            }
            if (type == "hello") { Deny(peer, LanHandshake.OldClientRefusal); return; }
            if (type != LanHandshake.HelloType) { Drop(peer); return; }
            if (!LanHandshake.TryParse(body, out int version, out string build, out string fingerprint, out string device, out string name)) { Deny(peer, "The join message was damaged."); return; }
            string why = LanHandshake.Check(version, fingerprint, Print, build, OwnBuild);
            if (why != "") { Deny(peer, why); return; }
            device = Clean(device, MaxDeviceChars);
            name = Clean(name);
            int oldSeat = Lobby.SeatOfDevice(device);
            int oldClient = oldSeat >= 0 ? Lobby.seats[oldSeat].client : -1;
            if (Lobby.Join(peer.id, name, NoDecks, Started, device) < 0)
            {
                Deny(peer, Started ? "No chair is waiting for that name. Use the same name as before." : "The game is full.");
                return;
            }
            peer.hello = true;
            // The same device came back while its old connection still looked alive: that one is dead weight now. Close it without freeing the chair.
            var stale = peers.Find(p => p != peer && p.hello && p.id == oldClient);
            if (stale != null) { peers.Remove(stale); stale.link.Close(); }
            SendTo(peer, "welcome|" + peer.id);
            BroadcastLobby();
            if (Started)
            {
                // A player coming back joins the running match: the same start, then every command so far (the engine replays the duel).
                SendTo(peer, "start|" + JsonUtility.ToJson(startMessage));
                foreach (var command in history) SendTo(peer, "do|" + command);
            }
        }

        private void Deny(Peer peer, string message)
        {
            SendTo(peer, "deny|" + message);
            Drop(peer);
        }

        // Before the start the chair is freed; during the duel it stays reserved for the same name (the duel pauses).
        private void Drop(Peer peer, bool brokeLimit = false)
        {
            peers.Remove(peer);
            peer.link.Close(brokeLimit);
            if (!peer.hello) return;
            Lobby.Leave(peer.id, Started);
            BroadcastLobby();
        }

        // A request from this player: "seat" (chair number), "deck" (a DeckWire message: name and card codes), "ready" ("1" / "0"). The host does it at once.
        public void Request(string type, string body)
        {
            if (IsHost) HostGets(0, type, body);
            else if (server != null) SendTo(server, type + "|" + body);
        }

        private void HostGets(int client, string type, string body)
        {
            if (Started) return;   // the chairs are fixed once the duel runs
            if (type == "seat" && int.TryParse(body, out int seat)) Lobby.Move(client, seat);
            else if (type == "deck")
            {
                // Nothing a client says about its deck is believed: the host decodes it and checks the rules itself. A refused deck changes nothing.
                if (!LanDeckCheck.TryAccept(body, out var deck, out string refusal)) { RefuseDeck(client, refusal); return; }
                Lobby.SetDeck(client, deck);
            }
            else if (type == "ready") Lobby.SetReady(client, body == "1");
            BroadcastLobby();
        }

        private void RefuseDeck(int client, string reason)
        {
            if (client == 0) { DeckRefused?.Invoke(reason); return; }
            var peer = peers.Find(p => p.hello && p.id == client);
            if (peer != null) SendTo(peer, "deckno|" + reason);
        }

        // A duel action of this player. The host accepts it only from the player who must decide, then everybody (the host too) runs it.
        public void SendCommand(string json)
        {
            if (IsHost) HostCommand(0, json);
            else if (server != null) SendTo(server, "cmd|" + json);
        }

        private void HostCommand(int client, string json)
        {
            if (!Started || MayAct == null) return;
            int seat = Lobby.SeatOfClient(client);
            if (!MayAct(seat) && MayAlways?.Invoke(seat, json) != true) return;
            history.Add(json);
            SendAll("do|" + json, true);
            CommandReceived?.Invoke(json);
        }

        private void BroadcastLobby()
        {
            SendAll("lobby|" + JsonUtility.ToJson(Lobby));
            Changed?.Invoke();
        }

        // lockstep: a line every player must get (the duel's commands). A transport with a broadcast (the relay) carries it as one message, but only when
        // every connection has said hello: a connection that has not must not get a game line.
        private void SendAll(string text, bool lockstep = false)
        {
            if (lockstep && peers.Count > 0 && peers.TrueForAll(p => p.hello) && hostTransport.Broadcast(text)) return;
            foreach (var peer in peers)
                if (peer.hello) SendTo(peer, text);
        }

        // Host: Start pressed. Everybody gets the same MatchSetup. The first player is chair 0 (the host).
        // Returns "" when the match started, or why it did not (a chair has a deck that cannot be played: the host never trusts a deck, see DuelSetup).
        public string StartMatch()
        {
            if (!IsHost || Started || Lobby.WhyNotStart() != "") return "";
            int seed = TestSeed ?? Environment.TickCount;
            if (TestSeed.HasValue) TestSeed++;   // each match of a test gets its own fixed seed (play again must deal new hands)
            if (seed == lastSeed) seed++;   // every duel of a session has its own shuffle
            if (!DuelSetup.TryFromLobby(Lobby, seed, out var setup, out string refusal)) return refusal;
            lastSeed = seed;
            Started = true;
            startMessage = setup;
            SendAll("start|" + JsonUtility.ToJson(setup));
            MatchStarted?.Invoke(setup);
            return "";
        }

        // Play again: the duel is over and the players go back to the room, with the same session, the same chairs and names, and the same room code. The host
        // resets the room (nobody is ready, a chair whose player left is empty) and tells everybody; a joiner asks the host. False = no finished duel to leave.
        public bool PlayAgain()
        {
            if (!Started) return false;
            if (!IsHost)
            {
                if (server == null) return false;
                SendTo(server, "again|");
                return true;
            }
            if (DuelIsOver?.Invoke() != true) return false;
            Started = false;
            history.Clear();
            startMessage = null;
            MayAct = null; MayAlways = null; DuelIsOver = null;
            foreach (var seat in Lobby.seats)
            {
                if (seat.taken && seat.away) seat.Clear();   // left at the end screen: the chair is empty now
                else seat.ready = false;
            }
            SendAll("again|");
            BroadcastLobby();
            RoundReset?.Invoke();
            return true;
        }

        // Host, in the room: one-on-one or two-on-two. Only when the players seated now fit (nobody sits in a chair that goes away).
        public string SetChairs(int chairs)
        {
            if (!IsHost || Started) return "";
            string why = Lobby.WhyNotChairs(chairs);
            if (why != "") return why;
            Lobby.chairs = chairs;
            BroadcastLobby();
            return "";
        }

        // The host ends the game for everybody (the only way a game with a missing player ends).
        public void EndGame()
        {
            if (!IsHost) return;
            SendAll("end|");
            Leave("You ended the game.");
        }

        // ---------------------------------------------------------------- client

        private void PumpClient()
        {
            if (server == null)
            {
                if (clientTransport == null) return;
                var state = clientTransport.Poll();
                if (state == ClientState.Failed) Fail(clientTransport.FailureText);
                else if (state == ClientState.Connected)
                {
                    server = new Peer { link = clientTransport.Link };
                    SendTo(server, LanHandshake.HelloType + "|" + LanHandshake.Hello(MyDevice, myName, Print, OwnBuild));
                    helloDeadline = Time.unscaledTime + HelloSeconds;
                }
                return;
            }

            var lines = readLines;
            lines.Clear();
            bool open = server.link.Read(lines, MaxHostLine);
            if (lines.Count > 0) heardHost = true;
            foreach (var line in lines)
            {
                if (dead) return;
                LinesSeen++;
                int bar = line.IndexOf('|');
                if (bar >= 0) ClientLine(line.Substring(0, bar), line.Substring(bar + 1));
            }
            if (dead) return;
            if (!open)
            {
                string reason = server.link.CloseReason;   // null on TCP; the relay says why it closed
                if (relayClient != null) Failure = relayClient.CloseFailure;
                if (gotLobby) { if (relayClient != null) OnlineFailed?.Invoke(Failure); }
                if (gotLobby) Lose(reason ?? "The host left the game.");
                else Fail(reason ?? (heardHost ? CannotReach : LanHandshake.OldHostMessage));   // a host of this build always answers a join; one that hangs up in silence is another version
            }
            else if (!heardHost && Time.unscaledTime > helloDeadline) Fail(LanHandshake.OldHostMessage);
        }

        private void ClientLine(string type, string body)
        {
            if (type == "welcome")
            {
                int.TryParse(body, out myClient);
            }
            else if (type == "deny") Fail(body);
            else if (type == "deckno") DeckRefused?.Invoke(body);
            else if (type == "lobby")
            {
                Lobby = JsonUtility.FromJson<LobbyState>(body);
                Changed?.Invoke();
                if (!gotLobby) { gotLobby = true; GotLobby?.Invoke(); }
            }
            else if (type == "start") { Started = true; startMessage = JsonUtility.FromJson<MatchSetup>(body); MatchStarted?.Invoke(startMessage); }
            else if (type == "do") CommandReceived?.Invoke(body);
            else if (type == "again")
            {
                Started = false;
                MayAct = null; MayAlways = null; DuelIsOver = null;
                RoundReset?.Invoke();
            }
            else if (type == "end") Lose("The host ended the game.");
        }

        private void Fail(string message)
        {
            dead = true;
            if (relayClient != null)
            {
                if (Failure == RelayFailure.None) Failure = relayClient.Failure != RelayFailure.None ? relayClient.Failure : RelayFailure.RelayUnavailable;
                OnlineFailed?.Invoke(Failure);
            }
            else if (joinTarget != null) message = LanErrors.Refused(message, joinTarget);   // a LAN join always says which address and port it tried, and why it failed
            ConnectFailed?.Invoke(message);
        }

        // ---------------------------------------------------------------- leaving

        public bool Involuntary { get; private set; }   // the game ended and the player did not choose it (the host left or ended it, the relay went away)
        public string EndHelp { get; private set; } = "";   // what the player can do next, for the end screen

        private void Lose(string message)
        {
            Involuntary = true;
            EndHelp = Failure != RelayFailure.None ? RelayText.Help(Failure) : "Ask the host to start a new game.";
            Leave(message);
        }

        // Drops the connection and returns to the mode picker, which shows the message. (Reloading the scene is the cleanest reset.)
        public void Leave(string message)
        {
            MenuMessage = message;
            // The next scene must show the mode picker, not start a duel: these settings belong to the LAN game that just ended.
            DuelController.SeedOverride = null;
            DuelController.LocalTurnIndex = -1;
            DuelController.PendingSetup = null;
            Close();
            Ended?.Invoke(message);
            if (ReloadOnLeave) SceneManager.LoadScene(SceneManager.GetActiveScene().path);
        }

        // Ends this session. A new one is made for the next Host / Join.
        public void Close()
        {
            if (this == null) return;   // already discarded (Leave, then a second Close)
            dead = true;
            if (Current == this) { Current = null; PowerPolicy.Refresh(); }
            Shutdown();
            Ui.Discard(gameObject);
        }

        private void OnDestroy() => Shutdown();

        // Closes every socket. Safe to call twice (Close, then OnDestroy), and in an EditMode test, where OnDestroy does not run.
        private void Shutdown()
        {
            hostTransport?.Stop();
            hostTransport = null;
            foreach (var peer in peers) peer.link.Close();
            peers.Clear();
            server?.link.Close();
            clientTransport?.Stop();
            if (announcer != null) announcer.Stop();   // the host's announcements (an EditMode test never runs OnDestroy)
        }
    }
}
