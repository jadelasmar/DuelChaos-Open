using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DuelChaos.View.PlayTests
{
    // A relay in a few hundred lines of test code: the same HTTP calls and the same framing as the relay the game talks to,
    // on a localhost TCP port, so duel tests need neither Node nor the network. It is not a copy of the Worker's code: it checks what the game
    // relies on (key, host token, three joiner slots, J / X / L / T / B / K, close 4001 when the host leaves) and nothing else. The real relay is checked by
    // the Explicit tests (RealRelayTests).
    public sealed class FakeRelay : IDisposable
    {
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        private sealed class Sock
        {
            public WebSocket Ws;
            public readonly SemaphoreSlim SendLock = new SemaphoreSlim(1);
            public int Id;   // 0 = the host
        }

        private sealed class Room
        {
            public string Code, Token;
            public Sock Host;
            public readonly Sock[] Joiners = new Sock[4];   // 1..3
        }

        private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        private readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
        private readonly List<Sock> everyone = new List<Sock>();
        private readonly object gate = new object();
        private readonly System.Random random = new System.Random(5);
        private volatile bool disposed;

        public string Key = "friends-key";
        public string Url => "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
        public int KeepAlivesFromHost, KeepAlivesFromJoiners, BroadcastFrames, ToOneFrames;   // what the relay saw
        public int RoomCount { get { lock (gate) return rooms.Count; } }
        public bool Legacy;             // behave like the relay before /status, 410 and K<id> limit: the game must still work against it
        public bool RefuseEverything;   // a test: every request gets 503, as when the free plan's daily limit is used up
        public readonly List<string> Requests = new List<string>();   // "METHOD path" (no query: the key could be in it), for a test to read

        public FakeRelay()
        {
            listener.Start();
            Task.Run(AcceptLoop);
        }

        private async Task AcceptLoop()
        {
            while (!disposed)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(); }
                catch (Exception) { return; }
                _ = Task.Run(() => Handle(client));
            }
        }

        // ---- HTTP

        private static async Task<string> ReadHead(NetworkStream stream)
        {
            var bytes = new List<byte>();
            var one = new byte[1];
            while (bytes.Count < 8192)
            {
                if (await stream.ReadAsync(one, 0, 1) == 0) return null;
                bytes.Add(one[0]);
                int n = bytes.Count;
                if (n >= 4 && bytes[n - 4] == '\r' && bytes[n - 3] == '\n' && bytes[n - 2] == '\r' && bytes[n - 1] == '\n') return Encoding.ASCII.GetString(bytes.ToArray());
            }
            return null;
        }

        private static async Task Respond(NetworkStream stream, int status, string body)
        {
            var data = Encoding.UTF8.GetBytes(body);
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status} X\r\nContent-Type: application/json\r\nContent-Length: {data.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(head, 0, head.Length);
            await stream.WriteAsync(data, 0, data.Length);
        }

        private static void Note(Exception e) => UnityEngine.Debug.LogWarning("FakeRelay: " + e.GetType().Name + ": " + e.Message);

        private static string Error(string text) => "{\"error\":\"" + text + "\"}";

        private async Task Handle(TcpClient client)
        {
            try
            {
                var stream = client.GetStream();
                string head = await ReadHead(stream);
                if (head == null) return;
                var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                var first = lines[0].Split(' ');
                string method = first[0], target = first[1];
                var headers = new Dictionary<string, string>();
                foreach (var line in lines.Skip(1)) { int colon = line.IndexOf(':'); if (colon > 0) headers[line.Substring(0, colon).Trim().ToLowerInvariant()] = line.Substring(colon + 1).Trim(); }
                string path = target, query = "";
                int q = target.IndexOf('?');
                if (q >= 0) { path = target.Substring(0, q); query = target.Substring(q + 1); }
                lock (gate) Requests.Add(method + " " + path);

                if (RefuseEverything) { await Respond(stream, 503, Error("daily limit")); return; }
                var early = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                if (!Legacy && early.Length == 3 && early[0] == "rooms" && early[2] == "status")   // public: no key
                {
                    string asked = early[1].ToUpperInvariant();
                    Room found;
                    lock (gate) rooms.TryGetValue(asked, out found);
                    bool hostThere = found?.Host != null, full = hostThere && found.Joiners[1] != null && found.Joiners[2] != null && found.Joiners[3] != null;
                    await Respond(stream, 200, "{\"exists\":" + (found != null ? "true" : "false") + ",\"hostConnected\":" + (hostThere ? "true" : "false") + ",\"full\":" + (full ? "true" : "false") + "}");
                    return;
                }
                headers.TryGetValue("x-relay-key", out string given);
                if (given == null) given = Query(query, "key") ?? "";
                if (given != Key) { await Respond(stream, 401, Error("wrong or missing key")); return; }

                var parts = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || parts[0] != "rooms") { await Respond(stream, 404, Error("not found")); return; }
                if (parts.Length == 1)
                {
                    if (method != "POST") { await Respond(stream, 405, Error("POST /rooms")); return; }
                    var room = NewRoom();
                    await Respond(stream, 201, "{\"code\":\"" + room.Code + "\",\"hostToken\":\"" + room.Token + "\"}");
                    return;
                }
                string code = parts[1].ToUpperInvariant();
                if (parts.Length != 3 || code.Length != 5 || code.Any(c => Alphabet.IndexOf(c) < 0)) { await Respond(stream, 400, Error("bad room code")); return; }
                if (!headers.TryGetValue("upgrade", out string upgrade) || upgrade.ToLowerInvariant() != "websocket") { await Respond(stream, 426, Error("WebSocket upgrade required")); return; }
                await Upgrade(client, stream, parts[2], code, Query(query, "token") ?? "", headers["sec-websocket-key"]);
            }
            catch (Exception) { }
            finally { }
        }

        private static string Query(string query, string name)
        {
            foreach (var pair in query.Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0 && pair.Substring(0, eq) == name) return Uri.UnescapeDataString(pair.Substring(eq + 1));
            }
            return null;
        }

        private Room NewRoom()
        {
            lock (gate)
            {
                string code;
                do code = new string(Enumerable.Range(0, 5).Select(_ => Alphabet[random.Next(Alphabet.Length)]).ToArray());
                while (rooms.ContainsKey(code));
                var room = new Room { Code = code, Token = Guid.NewGuid().ToString("N") };
                rooms[code] = room;
                return room;
            }
        }

        private async Task Upgrade(TcpClient client, NetworkStream stream, string action, string code, string token, string webSocketKey)
        {
            Room room;
            var sock = new Sock();
            lock (gate) rooms.TryGetValue(code, out room);
            if (room == null) { await Respond(stream, 404, Error("no such room")); return; }
            lock (gate)
            {
                if (action == "host")
                {
                    if (token != room.Token) { sock = null; }
                    else if (room.Host != null) { sock = null; }
                }
                else if (action == "join")
                {
                    if (room.Host == null) sock = null;
                    else
                    {
                        int slot = 1;
                        while (slot <= 3 && room.Joiners[slot] != null) slot++;
                        if (slot > 3) sock = null; else sock.Id = slot;
                    }
                }
                else sock = null;
            }
            if (sock == null)
            {
                int status = action == "host" && token != room.Token ? 401 : action == "join" && room.Host == null && !Legacy ? 410 : 409;
                string why = action == "host" ? "the host is already connected" : room.Host == null ? "the host is not connected" : "room full";
                await Respond(stream, status, Error(why));
                return;
            }

            string accept = Convert.ToBase64String(SHA1.Create().ComputeHash(Encoding.ASCII.GetBytes(webSocketKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            var reply = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
            await stream.WriteAsync(reply, 0, reply.Length);
            sock.Ws = WebSocket.CreateFromStream(stream, true, null, TimeSpan.Zero);
            Sock host = null;
            lock (gate)
            {
                everyone.Add(sock);
                if (action == "host") room.Host = sock; else { room.Joiners[sock.Id] = sock; host = room.Host; }
            }
            if (host != null) await SendTo(host, "J" + sock.Id);
            await Pump(room, sock);
        }

        // ---- the sockets

        private static async Task SendTo(Sock sock, string line)
        {
            await sock.SendLock.WaitAsync();
            try
            {
                if (sock.Ws.State == WebSocketState.Open)
                    await sock.Ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(line)), WebSocketMessageType.Text, true, CancellationToken.None);
            }
            catch (Exception e) { Note(e); }
            finally { sock.SendLock.Release(); }
        }

        private static async Task CloseWith(Sock sock, int code, string why)
        {
            await sock.SendLock.WaitAsync();
            try { if (sock.Ws.State == WebSocketState.Open) await sock.Ws.CloseOutputAsync((WebSocketCloseStatus)code, why, CancellationToken.None); }
            catch (Exception e) { Note(e); }
            finally { sock.SendLock.Release(); }
        }

        private async Task Pump(Room room, Sock sock)
        {
            var buffer = new byte[70000];
            try
            {
                while (sock.Ws.State == WebSocketState.Open)
                {
                    int n = 0;
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await sock.Ws.ReceiveAsync(new ArraySegment<byte>(buffer, n, buffer.Length - n), CancellationToken.None);
                        n += result.Count;
                    } while (!result.EndOfMessage && result.MessageType != WebSocketMessageType.Close);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    string message = Encoding.UTF8.GetString(buffer, 0, n);
                    if (sock.Id == 0) await FromHost(room, message); else await FromJoiner(room, sock, message);
                }
            }
            catch (Exception e) { Note(e); }
            await Left(room, sock);
        }

        private async Task FromJoiner(Room room, Sock sock, string message)
        {
            if (message == "~") KeepAlivesFromJoiners++;
            Sock host;
            lock (gate) host = room.Host;
            if (host != null) await SendTo(host, "L" + sock.Id + " " + message);
        }

        private int hostWindowCount;
        private long hostWindowStart;
        public int HostRateCuts;   // times the host was cut for sending more than 400 lines in a second, as the real relay does

        private async Task FromHost(Room room, string frame)
        {
            long now = Environment.TickCount;
            if (now - hostWindowStart >= 1000) { hostWindowStart = now; hostWindowCount = 0; }
            if (++hostWindowCount > 400)
            {
                HostRateCuts++;
                Sock host;
                lock (gate) host = room.Host;
                if (host != null) await CloseWith(host, 1008, "too many lines");
                return;
            }
            if (frame == "B ~") { KeepAlivesFromHost++; }
            if (frame.StartsWith("B "))
            {
                BroadcastFrames++;
                Sock[] all;
                lock (gate) all = room.Joiners.Where(j => j != null).ToArray();
                foreach (var joiner in all) await SendTo(joiner, frame.Substring(2));
                return;
            }
            if (frame.Length < 2 || (frame[0] != 'T' && frame[0] != 'K') || frame[1] < '1' || frame[1] > '3') return;
            Sock target;
            lock (gate) target = room.Joiners[frame[1] - '0'];
            if (target == null) return;
            if (frame[0] == 'K') { await CloseWith(target, !Legacy && frame.Length > 3 && frame.Substring(3) == "limit" ? 4004 : 4003, "kicked"); return; }
            ToOneFrames++;
            await SendTo(target, frame.Substring(3));
        }

        private async Task Left(Room room, Sock sock)
        {
            Sock host = null;
            Sock[] joiners = null;
            lock (gate)
            {
                everyone.Remove(sock);
                if (sock.Id == 0)
                {
                    rooms.Remove(room.Code);
                    room.Host = null;
                    joiners = room.Joiners.Where(j => j != null).ToArray();
                    for (int i = 0; i < room.Joiners.Length; i++) room.Joiners[i] = null;
                }
                else if (room.Joiners[sock.Id] == sock) { room.Joiners[sock.Id] = null; host = room.Host; }
            }
            if (joiners != null) foreach (var j in joiners) await CloseWith(j, 4001, "host left");
            if (host != null) await SendTo(host, "X" + sock.Id);
            try { sock.Ws.Dispose(); } catch (Exception) { }
        }

        // ---- test controls

        // The relay goes away: every connection breaks without a close frame (a restart, a deploy, the network).
        public void Crash()
        {
            Sock[] all;
            lock (gate) all = everyone.ToArray();
            foreach (var sock in all) try { sock.Ws.Abort(); } catch (Exception) { }
        }

        public void Dispose()
        {
            disposed = true;
            try { listener.Stop(); } catch (Exception) { }
            Crash();
        }
    }

}
