using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // A real LAN game inside one process: a host and clients (NetSession, the same code the game runs) talk over TCP sockets on localhost, and raw sockets play
    // an old build, a silent host and a hostile client. Nothing here is faked: only the two things that are one-per-machine in the game are set per session
    // (the device id and, for the mismatch tests, the fingerprint).
    public class LanLoopbackTests
    {
        private readonly List<NetSession> sessions = new List<NetSession>();
        private readonly List<Raw> raws = new List<Raw>();
        private TcpListener fake;

        [SetUp]
        public void SetUp()
        {
            NetSession.MenuMessage = null;
            NetSession.HelloSeconds = 4f;
            NetSession.TestDecks = CardFactory.PlayableStarterDecks().Select(SeatDeck.From).ToArray();   // (no lobby screen here to offer a deck: the chairs start with real decks)
        }

        [TearDown]
        public void TearDown()
        {
            NetSession.TestDecks = null;
            foreach (var raw in raws) raw.Dispose();
            raws.Clear();
            foreach (var session in sessions) if (session != null) session.Close();
            sessions.Clear();
            fake?.Stop();
            fake = null;
            NetSession.HelloSeconds = 10f;
            NetSession.MenuMessage = null;
        }

        // ---- helpers ----

        private sealed class Raw : IDisposable
        {
            private readonly TcpClient tcp;
            private readonly NetworkStream stream;
            private readonly StringBuilder pending = new StringBuilder();
            public readonly List<string> Lines = new List<string>();

            public Raw(int port) { tcp = new TcpClient("127.0.0.1", port) { NoDelay = true }; stream = tcp.GetStream(); }

            public void Send(string line) => SendBytes(Encoding.UTF8.GetBytes(line + "\n"));

            public void SendBytes(byte[] data)
            {
                try { stream.Write(data, 0, data.Length); } catch (Exception) { }   // (the host may have closed already: that is what some tests want)
            }

            public void Pump()
            {
                try
                {
                    var buffer = new byte[4096];
                    while (stream.DataAvailable)
                    {
                        int n = stream.Read(buffer, 0, buffer.Length);
                        if (n == 0) break;
                        pending.Append(Encoding.UTF8.GetString(buffer, 0, n));
                    }
                }
                catch (Exception) { }
                string text = pending.ToString();
                int end;
                while ((end = text.IndexOf('\n')) >= 0) { Lines.Add(text.Substring(0, end)); text = text.Substring(end + 1); }
                pending.Clear().Append(text);
            }

            public bool Closed
            {
                get
                {
                    try { return tcp.Client.Poll(0, SelectMode.SelectRead) && tcp.Available == 0; }
                    catch (Exception) { return true; }
                }
            }

            public void Dispose() { try { tcp.Close(); } catch (Exception) { } }
        }

        private static IEnumerator Until(Func<bool> condition, string what, float seconds = 30f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), "timed out waiting for: " + what);
        }

        private NetSession NewSession(string device)
        {
            var session = NetSession.Create(device);
            sessions.Add(session);
            return session;
        }

        private NetSession StartHost()
        {
            var host = NewSession("device-host");
            Assert.IsTrue(host.Host(29000 + UnityEngine.Random.Range(0, 900), "Host"), "the host could listen");
            return host;
        }

        private sealed class Client
        {
            public NetSession Session;
            public string Failed, DeckRefusal;
            public MatchSetup Match;
            public bool GotLobby;
            public readonly List<string> Commands = new List<string>();
        }

        private Client NewClient(int port, string name, string fingerprint = null, string build = null)
        {
            var client = new Client { Session = NewSession("device-" + name) };
            if (fingerprint != null) client.Session.Fingerprint = fingerprint;
            if (build != null) client.Session.Build = build;
            client.Session.GotLobby += () => client.GotLobby = true;
            client.Session.ConnectFailed += message => client.Failed = message;
            client.Session.DeckRefused += message => client.DeckRefusal = message;
            client.Session.MatchStarted += match => client.Match = match;
            client.Session.CommandReceived += json => client.Commands.Add(json);
            client.Session.Join("127.0.0.1", port, name);
            return client;
        }

        private IEnumerator Seat(NetSession host, params string[] names)
        {
            var clients = new List<Client>();
            foreach (string name in names)
            {
                var client = NewClient(host.Port, name);
                clients.Add(client);
                yield return Until(() => client.GotLobby, name + " has the lobby");   // one at a time: the chairs then go in this order (accepting is not ordered)
            }
            lastClients = clients;
        }

        private List<Client> lastClients;

        private static string DeckMessage(string name, int builtIn = 1)
        {
            var deck = CardFactory.PlayableStarterDecks()[builtIn];
            return DeckWire.Encode(name, deck.main, deck.extra);
        }

        // ---- a whole lobby to the start ----

        [UnityTest]
        public IEnumerator FourPlayersFillTheLobbyChooseDecksReadyAndStartWithTheSameDecksEverywhere()
        {
            var host = StartHost();
            yield return Seat(host, "Ana", "Bo", "Cy");
            var clients = lastClients;
            yield return Until(() => host.Lobby.Count == 4 && clients.All(c => c.Session.Lobby.Count == 4), "four seated, everywhere");

            clients[0].Session.Request("deck", DeckMessage("Ana's own", 1));
            yield return Until(() => host.Lobby.seats[1].deckName == "Ana's own" || clients[0].DeckRefusal != null, "the host took Ana's deck");
            Assert.IsNull(clients[0].DeckRefusal, "a valid deck is not refused");
            yield return Until(() => clients[2].Session.Lobby.seats[1].deckName == "Ana's own", "the others see its name");
            Assert.IsTrue(host.Lobby.seats[1].deckOk);
            Assert.AreEqual("Host", host.Lobby.seats[0].name);

            foreach (var c in clients) c.Session.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "everybody ready: " + host.Lobby.WhyNotStart());

            Assert.AreEqual("", host.StartMatch());
            yield return Until(() => clients.All(c => c.Match != null), "every client got the start message");
            Assert.IsTrue(host.Started);

            Assert.IsTrue(DuelSetup.TryFromMatch(clients[0].Match, out var reference, out string error), error);
            foreach (var c in clients)
            {
                Assert.IsTrue(DuelSetup.TryFromMatch(c.Match, out var setup, out error), error);
                Assert.AreEqual(clients[0].Match.seed, c.Match.seed, "one seed for everybody");
                for (int chair = 0; chair < 4; chair++)
                {
                    CollectionAssert.AreEqual(reference.Seats[chair].Main, setup.Seats[chair].Main, "chair " + chair);
                    CollectionAssert.AreEqual(reference.Seats[chair].Extra, setup.Seats[chair].Extra);
                }
            }
            CollectionAssert.AreEqual(host.Lobby.seats[1].deck.Main, reference.Seats[1].Main, "Ana's chair holds Ana's deck as the host stored it");
            CollectionAssert.AreEqual(CardFactory.PlayableStarterDecks()[0].main, reference.Seats[0].Main, "the host kept a built-in deck");
        }

        [UnityTest]
        public IEnumerator ActionsGoThroughTheHostAndArriveInTheSameOrderEverywhereAndOnlyFromThePlayerWhoMayAct()
        {
            var host = StartHost();
            yield return Seat(host, "Ana", "Bo", "Cy");
            var clients = lastClients;
            yield return Until(() => host.Lobby.Count == 4, "four seated");
            foreach (var c in clients) c.Session.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "ready");
            Assert.AreEqual("", host.StartMatch());
            yield return Until(() => clients.All(c => c.Match != null), "started");

            var hostGot = new List<string>();
            host.CommandReceived += json => hostGot.Add(json);
            host.MayAct = seat => seat == 1;   // it is the turn of chair 2A (Ana)
            clients[1].Session.SendCommand("{\"op\":\"intruder\"}");   // Bo (chair 1B... not allowed)
            clients[0].Session.SendCommand("{\"op\":\"a1\"}");
            clients[0].Session.SendCommand("{\"op\":\"a2\"}");
            clients[0].Session.SendCommand("{\"op\":\"a3\"}");
            yield return Until(() => clients.All(c => c.Commands.Count == 3) && hostGot.Count == 3, "three actions everywhere");
            string[] expected = { "{\"op\":\"a1\"}", "{\"op\":\"a2\"}", "{\"op\":\"a3\"}" };
            foreach (var c in clients) CollectionAssert.AreEqual(expected, c.Commands);
            CollectionAssert.AreEqual(expected, hostGot);
        }

        // Stop 4c: a player who does not have to decide can still give up, over the real TCP link, in a 1v1 and a 2v2 game; the duel ends on every machine.
        [UnityTest]
        public IEnumerator ASeatThatDoesNotHaveToDecideCanSurrenderAndTheDuelEndsOnEveryMachine([Values(2, 4)] int chairs)
        {
            var host = NewSession("device-host");
            Assert.IsTrue(host.Host(29000 + UnityEngine.Random.Range(0, 900), "Host", chairs));
            yield return Seat(host, chairs == 2 ? new[] { "Ana" } : new[] { "Ana", "Bo", "Cy" });
            var clients = lastClients;
            var engines = new Dictionary<NetSession, DuelEngine>();
            void Wire(NetSession session)
            {
                session.MatchStarted += match =>
                {
                    Assert.IsTrue(DuelSetup.TryFromMatch(match, out var setup, out string error), error);
                    var engine = DuelBuilder.MakeEngine(chairs == 2 ? DuelMode.Normal : DuelMode.Tag, setup, match.seed);
                    var sync = new DuelSync(session, call => { try { call(engine); } catch (InvalidOperationException) { } }, engine, session.MySeat);
                    engine.Start();
                    sync.Attach();
                    engines[session] = engine;
                };
            }
            Wire(host);
            foreach (var c in clients) Wire(c.Session);
            yield return Until(() => host.Lobby.Count == chairs, "seated");
            foreach (var c in clients) c.Session.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "ready");
            Assert.AreEqual("", host.StartMatch());
            yield return Until(() => engines.Count == chairs, "every machine built its engine");

            var ana = clients[0].Session;   // chair 1: not the player whose decision it is (chair 0 starts)
            var engineOfAna = engines[ana];
            Assert.AreNotEqual(engineOfAna.PendingPrompt?.Seat ?? engineOfAna.ActiveSeat, engineOfAna.TurnOrder[ana.MySeat]);
            engineOfAna.Surrender(engineOfAna.TurnOrder[ana.MySeat].Team);
            yield return Until(() => engines.Values.All(e => e.IsOver), "the duel ended everywhere");
            foreach (var e in engines.Values) Assert.AreEqual(e.OpposingTeam(e.TurnOrder[ana.MySeat].Team), e.Winner);
        }

        // Stop 5a over real TCP: the duel ends, Play again brings every machine back to the room on the same sessions, the host starts again with a new seed, and the
        // opening hands are identical everywhere, twice in a row.
        [UnityTest]
        public IEnumerator PlayAgainOverTcpTwiceGivesNewSeedsAndIdenticalHandsOnEveryMachine([Values(2, 4)] int chairs)
        {
            var host = NewSession("device-host");
            Assert.IsTrue(host.Host(29000 + UnityEngine.Random.Range(0, 900), "Host", chairs));
            yield return Seat(host, chairs == 2 ? new[] { "Ana" } : new[] { "Ana", "Bo", "Cy" });
            var clients = lastClients;
            var all = new List<NetSession> { host };
            all.AddRange(clients.Select(c => c.Session));
            var engines = new Dictionary<NetSession, DuelEngine>();
            var syncs = new Dictionary<NetSession, DuelSync>();
            int resets = 0;
            foreach (var session in all)
            {
                var s = session;
                s.RoundReset += () => { resets++; syncs[s].Detach(); };
                s.MatchStarted += match =>
                {
                    Assert.IsTrue(DuelSetup.TryFromMatch(match, out var setup, out string error), error);
                    var engine = DuelBuilder.MakeEngine(chairs == 2 ? DuelMode.Normal : DuelMode.Tag, setup, match.seed);
                    var sync = new DuelSync(s, call => { try { call(engine); } catch (InvalidOperationException) { } }, engine, s.MySeat);
                    engine.Start();
                    sync.Attach();
                    engines[s] = engine;
                    syncs[s] = sync;
                };
            }
            string Hands(NetSession s) => string.Join(" | ", engines[s].TurnOrder.Select(seat => string.Join(",", seat.Hand.Select(c => c.Code))));

            IEnumerator StartRound()
            {
                foreach (var c in clients) c.Session.Request("ready", "1");
                host.Request("ready", "1");
                yield return Until(() => host.Lobby.WhyNotStart() == "", "ready");
                Assert.AreEqual("", host.StartMatch());
                yield return Until(() => engines.Count == chairs && all.All(s => engines.ContainsKey(s) && !engines[s].IsOver), "every machine built its engine");
            }

            yield return Until(() => host.Lobby.Count == chairs, "seated");
            yield return StartRound();
            string previous = Hands(host);
            foreach (var s in all) Assert.AreEqual(previous, Hands(s));
            for (int round = 1; round <= 2; round++)
            {
                var old = all.ToDictionary(s => s, s => engines[s]);
                var ana = clients[0].Session;
                old[ana].Surrender(old[ana].TurnOrder[ana.MySeat].Team);
                yield return Until(() => all.All(s => engines[s].IsOver), "the duel ended everywhere");
                Assert.IsTrue(round == 1 ? host.PlayAgain() : ana.PlayAgain());
                yield return Until(() => resets == all.Count && all.All(s => !s.Started), "everybody is back in the room");
                resets = 0;
                Assert.IsTrue(all.All(s => s != null), "the same sessions");
                yield return Until(() => clients.All(c => c.Session.Lobby.Count == chairs && !c.Session.Lobby.seats[0].ready), "the clients see the room");
                yield return StartRound();
                Assert.IsTrue(all.All(s => !ReferenceEquals(engines[s], old[s])), "new engines");
                string hands = Hands(host);
                foreach (var s in all) Assert.AreEqual(hands, Hands(s), "identical opening hands on every machine");
                Assert.AreNotEqual(previous, hands, "a new shuffle");
                previous = hands;
            }
        }

        // ---- decks the host refuses ----

        [UnityTest]
        public IEnumerator AnInvalidDeckIsRefusedWithAPlainReasonOnlyForThatPlayerAndTheChairKeepsItsDeckAndReady()
        {
            var host = StartHost();
            yield return Seat(host, "Ana", "Bo");
            var ana = lastClients[0];
            string before = host.Lobby.seats[1].deckName;
            ana.Session.Request("ready", "1");
            yield return Until(() => host.Lobby.seats[1].ready, "Ana is ready");

            var tooSmall = DeckWire.Encode("Tiny", CardFactory.PlayableStarterDecks()[0].main.Take(12).ToList(), new List<string>());
            ana.Session.Request("deck", tooSmall);
            yield return Until(() => ana.DeckRefusal != null, "Ana was told why");
            StringAssert.Contains("minimum is 40", ana.DeckRefusal);
            Assert.IsNull(lastClients[1].DeckRefusal, "nobody else is told");
            Assert.AreEqual(before, host.Lobby.seats[1].deckName, "the chair keeps the deck it had");
            Assert.IsTrue(host.Lobby.seats[1].ready, "a refused deck changes nothing, so Ready stays");

            ana.DeckRefusal = null;
            ana.Session.Request("deck", "complete nonsense");
            yield return Until(() => ana.DeckRefusal != null, "a damaged message gets an answer too");
            Assert.IsTrue(host.Lobby.seats[1].deckOk);
            Assert.IsTrue(sessions.All(s => s != null), "the host is still running");
        }

        [UnityTest]
        public IEnumerator AValidDeckChangedAfterReadyCancelsReadyAndTheHostNeedsItAgainBeforeStarting()
        {
            var host = StartHost();
            yield return Seat(host, "Ana", "Bo", "Cy");
            foreach (var c in lastClients) c.Session.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "ready");
            lastClients[2].Session.Request("deck", DeckMessage("Cy's", 2));
            yield return Until(() => host.Lobby.seats[3].deckName == "Cy's", "changed");
            Assert.IsFalse(host.Lobby.seats[3].ready);
            StringAssert.Contains("not ready", host.Lobby.WhyNotStart());
            Assert.AreEqual("", host.StartMatch(), "StartMatch does nothing while the lobby is not ready");
            Assert.IsFalse(host.Started);
        }

        // ---- the version check ----

        [UnityTest]
        public IEnumerator AClientWithAnotherCardSetIsRefusedAtJoinAndLeavesNothingBehindInTheLobby()
        {
            var host = StartHost();
            var odd = NewClient(host.Port, "Odd", "0000000000000000");
            yield return Until(() => odd.Failed != null, "the client was refused");
            StringAssert.Contains("different card set; update the game", odd.Failed.ToLowerInvariant());
            Assert.IsFalse(odd.GotLobby);
            yield return null;
            Assert.AreEqual(1, host.Lobby.Count, "only the host sits there");
            Assert.AreEqual(0, host.Lobby.seats.Count(s => s.taken && s.name == "Odd"));
        }

        [UnityTest]
        public IEnumerator AClientOfAnotherBuildIsRefusedAtJoinEvenWithTheSameCardSetAndLeavesNothingBehind()
        {
            var host = StartHost();
            var odd = NewClient(host.Port, "Odd", build: "0000000000000000");
            yield return Until(() => odd.Failed != null, "the client was refused");
            Assert.AreEqual("Different version of the game; update the game.", odd.Failed.Split('\n')[0]);
            StringAssert.StartsWith("Details: wrong version (127.0.0.1:", odd.Failed.Split('\n')[1], "the address and port tried, and the reason");
            Assert.IsFalse(odd.GotLobby);
            yield return null;
            Assert.AreEqual(1, host.Lobby.Count, "only the host sits there");
            Assert.AreEqual(0, host.Lobby.seats.Count(s => s.taken && s.name == "Odd"));
            var same = NewClient(host.Port, "Same");
            yield return Until(() => same.GotLobby, "a client of this build still joins");
        }

        [UnityTest]
        public IEnumerator AHostWithAnotherBuildRefusesAnHonestClientOfThisBuild()
        {
            var host = StartHost();
            host.Build = "ffffffffffffffff";
            var client = NewClient(host.Port, "Honest");
            yield return Until(() => client.Failed != null, "refused");
            Assert.AreEqual("Different version of the game; update the game.", client.Failed.Split('\n')[0]);
            StringAssert.StartsWith("Details: wrong version (127.0.0.1:", client.Failed.Split('\n')[1], "the address and port tried, and the reason");
            Assert.AreEqual(1, host.Lobby.Count);
        }

        [UnityTest]
        public IEnumerator AClientOfAnotherBuildCannotTakeTheChairOfAPlayerWhoLeftARunningGame()
        {
            var host = StartHost();
            yield return Seat(host, "Ana", "Bo", "Cy");
            foreach (var c in lastClients) c.Session.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "ready");
            Assert.AreEqual("", host.StartMatch());
            yield return Until(() => lastClients.All(c => c.Match != null), "started");
            lastClients[0].Session.Close();
            yield return Until(() => host.Lobby.seats[1].away, "Ana is away");
            yield return null;
            var back = NewClient(host.Port, "Ana", build: "1111111111111111");
            yield return Until(() => back.Failed != null, "refused");
            Assert.AreEqual("Different version of the game; update the game.", back.Failed.Split('\n')[0]);
            StringAssert.StartsWith("Details: wrong version (127.0.0.1:", back.Failed.Split('\n')[1], "the address and port tried, and the reason");
            Assert.IsNull(back.Match, "no start message for a build that does not match");
            Assert.IsTrue(host.Lobby.seats[1].away, "the chair still waits for the real player");
        }

        [UnityTest]
        public IEnumerator AClientOfTheBuildBeforeThisOneWithoutABuildFieldIsRefusedWithTheVersionMessageAndTakesNoSeat()
        {
            var host = StartHost();
            var raw = new Raw(host.Port);
            raws.Add(raw);
            raw.Send($"{LanHandshake.HelloType}|2|{CatalogFingerprint.Current}|dev-4b|FourB");   // exactly what stop 4b sends
            yield return Until(() => { raw.Pump(); return raw.Lines.Any(l => l.StartsWith("deny|")); }, "a deny arrived");
            string deny = raw.Lines.First(l => l.StartsWith("deny|")).ToLowerInvariant();
            StringAssert.Contains("different version of the game", deny);
            StringAssert.Contains("update the game", deny);
            StringAssert.DoesNotContain("damaged", deny);
            yield return Until(() => raw.Closed, "closed");
            Assert.AreEqual(1, host.Lobby.Count);
        }

        [UnityTest]
        public IEnumerator HellosWithTheBuildCutShortStuffedOrMutatedNeverTakeASeatAndTheHostKeepsRunning()
        {
            var host = StartHost();
            string own = BuildIdentity.Current;
            string good = LanHandshake.Hello("dev-fuzz", "Fuzz", CatalogFingerprint.Current, own);
            var bodies = new List<string>
            {
                good.Replace(own, ""), good.Replace(own, own.ToUpperInvariant()), good.Replace(own, own + "x"), good.Replace(own, new string('a', 500)),
                good.Replace(own, "a|b|c|d"), good.Replace(own, "\u0001\u001f\u001e"), "3|" + CatalogFingerprint.Current + "|dev|name",
            };
            for (int cut = 0; cut < good.Length - 12; cut += 5) bodies.Add(good.Substring(0, cut));
            foreach (string body in bodies)
            {
                var raw = new Raw(host.Port);
                raws.Add(raw);
                raw.Send(LanHandshake.HelloType + "|" + body);
                for (int i = 0; i < 6; i++) { raw.Pump(); yield return null; }
                Assert.AreEqual(1, host.Lobby.Count, "no seat for: " + body);
                Assert.IsFalse(raw.Lines.Any(l => l.StartsWith("welcome|")), "no welcome for: " + body);
                raw.Dispose();
            }
            var ok = NewClient(host.Port, "Fine");
            yield return Until(() => ok.GotLobby, "the host still serves an honest client");
        }

        [UnityTest]
        public IEnumerator AClientOfAnOlderProtocolIsRefusedWithTheVersionMessage()
        {
            var host = StartHost();
            var raw = new Raw(host.Port);
            raws.Add(raw);
            raw.Send($"{LanHandshake.HelloType}|1|{CatalogFingerprint.Current}|dev-old|OldGuy");
            yield return Until(() => { raw.Pump(); return raw.Lines.Any(l => l.StartsWith("deny|")); }, "a deny arrived");
            StringAssert.Contains("update the game", raw.Lines.First(l => l.StartsWith("deny|")).ToLowerInvariant());
            yield return Until(() => raw.Closed, "the host closed the connection");
            Assert.AreEqual(1, host.Lobby.Count);
        }

        [UnityTest]
        public IEnumerator TheOldPathHandshakeOfAnOldClientGetsAClearDenyNotASeatAndNotACrash()
        {
            var host = StartHost();
            var raw = new Raw(host.Port);
            raws.Add(raw);
            raw.Send("hello|dev-old|OldGuy");   // exactly what the old build sends
            yield return Until(() => { raw.Pump(); return raw.Lines.Any(l => l.StartsWith("deny|")); }, "a deny arrived");
            StringAssert.Contains("update the game", raw.Lines.First(l => l.StartsWith("deny|")).ToLowerInvariant());
            yield return Until(() => raw.Closed, "closed");
            Assert.AreEqual(1, host.Lobby.Count);
        }

        [UnityTest]
        public IEnumerator JoiningAPortNobodyListensOnSaysCannotReachWithARefusedDetailsLine()
        {
            var listener = new TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            int closedPort = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();   // the port is free again: a connect is refused
            var client = NewClient(closedPort, "Lost");
            yield return Until(() => client.Failed != null, "the join failed");
            var lines = client.Failed.Split('\n');
            Assert.AreEqual(LanErrors.CannotReach, lines[0]);
            StringAssert.Contains("Details:", lines[1]);
            StringAssert.Contains("127.0.0.1:" + closedPort, lines[1]);
        }

        [UnityTest]
        public IEnumerator ANewClientThatMeetsAnOldHostWhichHangsUpSaysSoAtOnce()
        {
            fake = new TcpListener(System.Net.IPAddress.Loopback, 0);
            fake.Start();
            var client = NewClient(((System.Net.IPEndPoint)fake.LocalEndpoint).Port, "Neo");
            var accepted = fake.AcceptTcpClient();   // the old host reads the first line, does not know it, and closes
            accepted.Close();
            yield return Until(() => client.Failed != null, "the client gave up with a message");
            Assert.AreEqual(LanHandshake.OldHostMessage, client.Failed.Split('\n')[0]);
            StringAssert.StartsWith("Details: connected, but no answer to the join message (127.0.0.1:", client.Failed.Split('\n')[1], "the address and port tried, and the reason");
        }

        [UnityTest]
        public IEnumerator ANewClientThatMeetsAHostWhichNeverAnswersGivesUpWithTheSameMessageInsteadOfHanging()
        {
            fake = new TcpListener(System.Net.IPAddress.Loopback, 0);
            fake.Start();
            var client = NewClient(((System.Net.IPEndPoint)fake.LocalEndpoint).Port, "Neo");
            using (var silent = fake.AcceptTcpClient())
            {
                yield return Until(() => client.Failed != null, "the client gave up", 30f);
                Assert.AreEqual(LanHandshake.OldHostMessage, client.Failed.Split('\n')[0]);
                StringAssert.StartsWith("Details: connected, but no answer to the join message (127.0.0.1:", client.Failed.Split('\n')[1], "the address and port tried, and the reason");
            }
        }

        // ---- leaving and joining late ----

        [UnityTest]
        public IEnumerator ALateJoinerAfterTheStartIsRefusedAndTheRunningGameIsUntouched()
        {
            var host = StartHost();
            yield return Seat(host, "Ana", "Bo", "Cy");
            foreach (var c in lastClients) c.Session.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "ready");
            Assert.AreEqual("", host.StartMatch());
            yield return Until(() => lastClients.All(c => c.Match != null), "started");

            var late = NewClient(host.Port, "Late");
            yield return Until(() => late.Failed != null, "Late was refused");
            Assert.IsNotEmpty(late.Failed);
            Assert.AreEqual(4, host.Lobby.Count);
            Assert.AreEqual(0, host.Lobby.seats.Count(s => s.name == "Late"));
        }

        // ---- hostile input ----

        private IEnumerator HelloAsAnHonestClient(Raw raw, NetSession host, string name)
        {
            raw.Send(LanHandshake.HelloType + "|" + LanHandshake.Hello("device-raw-" + name, name, CatalogFingerprint.Current, BuildIdentity.Current));
            yield return Until(() => { raw.Pump(); return raw.Lines.Any(l => l.StartsWith("lobby|")); }, "the raw client is in the lobby");
        }

        [UnityTest]
        public IEnumerator ALineWithoutAnEndThatNeverStopsIsCutOffAndTheHostKeepsRunning()
        {
            var host = StartHost();
            var raw = new Raw(host.Port);
            raws.Add(raw);
            yield return HelloAsAnHonestClient(raw, host, "Flood");
            var chunk = Enumerable.Repeat((byte)'A', 8192).ToArray();
            for (int i = 0; i < 40 && !raw.Closed; i++) { raw.SendBytes(chunk); yield return null; }   // 320 KB and no line end
            yield return Until(() => raw.Closed, "the host closed the connection");
            yield return Until(() => host.Lobby.Count == 1, "the flooder's chair is free again");
            var ok = NewClient(host.Port, "Fine");
            yield return Until(() => ok.GotLobby, "an honest client can still join");
        }

        [UnityTest]
        public IEnumerator ASpamOfMessagesInOneBurstGetsTheConnectionClosedAndDoesNotSlowTheOthers()
        {
            var host = StartHost();
            var raw = new Raw(host.Port);
            raws.Add(raw);
            yield return HelloAsAnHonestClient(raw, host, "Spam");
            var burst = new StringBuilder();
            string deck = DeckMessage("Spam deck");
            for (int i = 0; i < 1500; i++) burst.Append("deck|").Append(deck).Append('\n');
            raw.SendBytes(Encoding.UTF8.GetBytes(burst.ToString()));
            yield return Until(() => raw.Closed, "closed");
            yield return Until(() => host.Lobby.Count == 1, "the spammer's chair is free again");
        }

        [UnityTest]
        public IEnumerator RandomLinesTruncatedDecksAndHugeCountsNeverStopTheHostOrChangeAnyChair()
        {
            var host = StartHost();
            var raw = new Raw(host.Port);
            raws.Add(raw);
            yield return HelloAsAnHonestClient(raw, host, "Fuzz");
            yield return Until(() => host.Lobby.seats[1].taken, "seated");
            string deckBefore = host.Lobby.seats[1].deckName;
            var random = new System.Random(99);
            string valid = DeckMessage("Valid", 1);
            var lines = new List<string>
            {
                "deck|", "deck|a", "deck|a|b", "deck|a|b|c|d", "deck|" + new string(',', 1000), "deck|x|" + string.Join(",", Enumerable.Repeat("A", 900)) + "|",
                "seat|abc", "seat|-5", "seat|99999999999", "ready|", "cmd|", "cmd|{", "|", "||", "type-without-bar", "unknown|body",
            };
            for (int cut = 0; cut < valid.Length; cut += 7) lines.Add("deck|" + valid.Substring(0, cut));
            var bytes = new byte[600];
            for (int i = 0; i < 40; i++)
            {
                random.NextBytes(bytes);
                lines.Add(Encoding.UTF8.GetString(bytes, 0, random.Next(0, bytes.Length)).Replace('\n', ' ').Replace('\r', ' '));
            }
            // (sent a few at a time: the burst limit is for spam, this test is about content)
            for (int i = 0; i < lines.Count && !raw.Closed; i += 8)
            {
                raw.Send(string.Join("\n", lines.Skip(i).Take(8)));
                yield return new WaitForSecondsRealtime(0.12f);   // about 65 lines a second: the limit is 100, and this test is about content, not about spam
            }
            yield return null;
            yield return null;
            Assert.AreEqual(deckBefore, host.Lobby.seats[1].deckName, "no garbage changed the chair's deck");
            var ok = NewClient(host.Port, "Fine");
            yield return Until(() => ok.GotLobby, "the host still serves an honest client");
        }

        // ---- unparked (Part 3) ----
        [UnityTest]
        public IEnumerator APlayerWhoComesBackToARunningGameGetsTheSameStartMessageWithTheSameSeed()
        {
            var host = StartHost();
            yield return Seat(host, "Ana", "Bo", "Cy");
            lastClients[0].Session.Request("deck", DeckMessage("Ana's own", 2));
            yield return Until(() => host.Lobby.seats[1].deckName == "Ana's own", "deck");
            foreach (var c in lastClients) c.Session.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "ready");
            Assert.AreEqual("", host.StartMatch());
            yield return Until(() => lastClients.All(c => c.Match != null), "started");
            var first = lastClients[0].Match;

            lastClients[0].Session.Close();
            yield return Until(() => host.Lobby.seats[1].away, "Ana is away");
            yield return null;
            var back = NewClient(host.Port, "Ana");   // (the same device id comes from the same name in these tests)
            yield return Until(() => back.Match != null, "Ana got the start message again");
            Assert.AreEqual(first.seed, back.Match.seed, "same seed: a replayed duel is the same duel");
            CollectionAssert.AreEqual(first.decks, back.Match.decks);
            CollectionAssert.AreEqual(first.names, back.Match.names);
        }
        [UnityTest]
        public IEnumerator APlayerWhoDisconnectsInTheLobbyFreesTheChairAndNoDeckIsLeftForTheNextOne()
        {
            var host = StartHost();
            yield return Seat(host, "Ana", "Bo");
            lastClients[0].Session.Request("deck", DeckMessage("Ana's own", 2));
            yield return Until(() => host.Lobby.seats[1].deckName == "Ana's own", "Ana's deck");
            lastClients[0].Session.Close();
            yield return Until(() => !host.Lobby.seats[1].taken, "the host noticed the disconnect");
            Assert.AreEqual("", host.Lobby.seats[1].deckName);
            Assert.IsNull(host.Lobby.seats[1].deck);
            Assert.IsFalse(host.Lobby.seats[1].deckOk);
            yield return Until(() => lastClients[1].Session.Lobby.Count == 2, "the other client sees it");

            var newcomer = NewClient(host.Port, "Dee");
            yield return Until(() => newcomer.GotLobby, "Dee is in");
            yield return Until(() => host.Lobby.seats[1].taken, "Dee sits in the freed chair");
            Assert.AreEqual("Dee", host.Lobby.seats[1].name);
            Assert.AreEqual(CardFactory.PlayableStarterDecks()[1].name, host.Lobby.seats[1].deckName, "a built-in deck, not Ana's");
        }

    }
}
