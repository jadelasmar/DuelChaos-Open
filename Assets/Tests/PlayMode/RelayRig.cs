using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.PlayTests
{
    // What every relay test needs: a FakeRelay, sessions that talk to it, a log that is checked for the friends key at the end.
    public abstract class RelayRig
    {
        protected FakeRelay Relay;
        protected readonly List<NetSession> Sessions = new List<NetSession>();
        protected readonly List<string> Logs = new List<string>();

        protected virtual RelayConfig Config => new RelayConfig(Relay.Url, Relay.Key);
        protected virtual string Secret => Relay.Key;   // the one text that must never appear in a log

        protected sealed class Player
        {
            public NetSession Session;
            public string Failed, DeckRefusal, EndedWith;
            public RelayFailure Failure;
            public MatchSetup Match;
            public bool GotLobby;
            public int Commands;
            public readonly List<string> CommandLines = new List<string>();
        }

        // (the threaded event: the relay logs from its background tasks, and a key leaked there must be seen too)
        private void OnLog(string text, string stack, LogType type) { lock (Logs) Logs.Add(text); }

        [SetUp]
        public void RigSetUp()
        {
            Relay = new FakeRelay();
            NetSession.TestDecks = CardFactory.PlayableStarterDecks().Select(SeatDeck.From).ToArray();   // (the sessions here have no lobby screen to offer a deck: the chairs start with real decks)
            NetSession.TestSeed = 7;   // the same duel every run: a seed from the clock made the bot's duels (and their length) differ from run to run
            NetSession.MenuMessage = null;
            NetSession.HelloSeconds = 4f;
            Logs.Clear();
            Joiners.Clear();
            JoinerCreated = null;
            Host = null;
            HostCode = null;
            Application.logMessageReceivedThreaded += OnLog;
        }

        [TearDown]
        public void RigTearDown()
        {
            foreach (var session in Sessions) if (session != null) session.Close();
            Sessions.Clear();
            string key = Secret;
            Relay.Dispose();
            NetSession.TestDecks = null;
            NetSession.TestSeed = null;
            NetSession.HelloSeconds = 10f;
            NetSession.MenuMessage = null;
            RelayConnection.KeepAliveMilliseconds = 20000;
            Application.logMessageReceivedThreaded -= OnLog;
            // The friends key must be in no log line of any test (a room code may be).
            string[] seen;
            lock (Logs) seen = Logs.ToArray();
            Assert.IsFalse(seen.Any(l => l.Contains(key)), "the friends key was logged");
        }

        protected IEnumerator Until(Func<bool> condition, string what, float seconds = 30f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), "timed out waiting for: " + what + " | " + Describe());
        }

        private string Describe() => string.Join("; ", Sessions.Where(x => x != null).Select(x => $"{(x.IsHost ? "host" : "joiner")} lobby={x.Lobby.Count} failure={x.Failure}")) +
            $" | relay rooms={Relay.RoomCount} toOne={Relay.ToOneFrames} bcast={Relay.BroadcastFrames} | logs: " + string.Join(" / ", Logs.Take(6));

        protected NetSession NewSession(string device)
        {
            var session = NetSession.Create(device);
            session.ReloadOnLeave = false;
            Sessions.Add(session);
            return session;
        }

        protected string HostCode;

        protected IEnumerator OpenRoom(NetSession host = null, int chairs = LobbyState.Seats)
        {
            host = host ?? NewSession("device-host");
            HostCode = null;
            host.RoomOpened += code => HostCode = code;
            Assert.IsTrue(host.HostOnline("Host", Config, chairs));
            yield return Until(() => HostCode != null || host.Failure != RelayFailure.None, "the room opened");
            Assert.AreEqual(RelayFailure.None, host.Failure, host.FailureText);
            Assert.AreEqual(5, HostCode.Length);
            Host = host;
        }

        protected NetSession Host;

        protected Player NewJoiner(string name, string code = null, RelayConfig? config = null, string fingerprint = null, string build = null)
        {
            var player = new Player { Session = NewSession("device-" + name) };
            if (fingerprint != null) player.Session.Fingerprint = fingerprint;
            if (build != null) player.Session.Build = build;
            player.Session.GotLobby += () => player.GotLobby = true;
            player.Session.ConnectFailed += message => player.Failed = message;
            player.Session.OnlineFailed += why => player.Failure = why;
            player.Session.DeckRefused += message => player.DeckRefusal = message;
            player.Session.MatchStarted += match => player.Match = match;
            player.Session.Ended += message => player.EndedWith = message;
            player.Session.CommandReceived += json => { player.Commands++; player.CommandLines.Add(json); };
            JoinerCreated?.Invoke(player);
            player.Session.JoinOnline(code ?? HostCode, name, config ?? Config);
            return player;
        }

        protected List<Player> Joiners = new List<Player>();
        protected Action<Player> JoinerCreated;   // a test wires its own handlers before the first line can arrive

        // Seats the joiners one at a time, so the chairs go in this order.
        protected IEnumerator SeatJoiners(params string[] names)
        {
            foreach (string name in names)
            {
                var player = NewJoiner(name);
                Joiners.Add(player);
                yield return Until(() => player.GotLobby || player.Failed != null, name + " has the lobby");
                Assert.IsNull(player.Failed, name + " joined: " + player.Failed);
            }
        }

        protected IEnumerator ReadyAndStart()
        {
            yield return Until(() => Host.Lobby.Count == Host.Lobby.chairs && Joiners.All(j => j.Session.Lobby.Count == Host.Lobby.chairs), "every chair seated, everywhere");
            foreach (var j in Joiners) j.Session.Request("ready", "1");
            Host.Request("ready", "1");
            yield return Until(() => Host.Lobby.WhyNotStart() == "", "everybody ready");
            Assert.AreEqual("", Host.StartMatch());
            yield return Until(() => Joiners.All(j => j.Match != null), "every joiner got the start message");
        }

        protected static string DeckMessage(string name, int builtIn = 1)
        {
            var deck = CardFactory.PlayableStarterDecks()[builtIn];
            return DeckWire.Encode(name, deck.main, deck.extra);
        }
    }
}
