using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace DuelChaos.View
{
    // The relay as a transport. The host holds ONE socket; the relay tells it who is who with a prefix, and this class
    // turns that back into one INetLink per joiner, so NetSession, LanHandshake, LanDeckCheck and DuelSync cannot tell it from TCP.
    //   relay -> host: J<id> joiner came | X<id> joiner left | L<id> <line> a line from that joiner
    //   host -> relay: T<id> <line> to one joiner | B <line> to every joiner | K<id> close that joiner
    public static class RelayWire
    {
        public const int HostLinesPerSecond = 200;   // half the relay's 400: a pause can send two windows at once (RelaySendPacer)
        public const int JoinerLinesPerSecond = 90;  // under the relay's 100
        public const int HostLeftCode = 4001, ExpiredCode = 4002, KickedCode = 4003, LimitCode = 4004, TooFastCode = 1008, TooLongCode = 1009;

        private static readonly Regex Code = new Regex("^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{5}$", RegexOptions.Compiled);
        private static readonly Regex Status = new Regex("\\b(401|404|409|410|426|429)\\b", RegexOptions.Compiled);

        public static string NormalizeCode(string code) => (code ?? "").Trim().ToUpperInvariant();
        public static bool IsCode(string code) => Code.IsMatch(code);

        public static Uri WebSocketUri(string baseUrl, string path)
        {
            string url = baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? "wss://" + baseUrl.Substring(8)
                       : baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "ws://" + baseUrl.Substring(7) : baseUrl;
            return new Uri(url + path);
        }

        public static RelayFailure FromStatus(int status, bool joining, string body = "")
        {
            switch (status)
            {
                case 401: return RelayFailure.WrongKey;
                case 400: case 404: return joining ? RelayFailure.RoomNotFound : RelayFailure.RelayUnavailable;
                case 410: return joining ? RelayFailure.HostLeft : RelayFailure.RelayUnavailable;   // the host is not connected
                case 409: return !joining ? RelayFailure.RelayUnavailable : body.IndexOf("full", StringComparison.OrdinalIgnoreCase) >= 0 ? RelayFailure.RoomFull : RelayFailure.RoomNotFound;
                case 429: return RelayFailure.TooManyTries;
                default: return RelayFailure.RelayUnavailable;
            }
        }

        // A failed upgrade: the status is only in the exception text, and which runtime writes it decides how. No status found = the relay could not be reached.
        public static RelayFailure FromException(Exception e, bool joining)
        {
            for (var x = e; x != null; x = x.InnerException)
            {
                var match = Status.Match(x.Message ?? "");
                if (match.Success) return FromStatus(int.Parse(match.Value), joining);
            }
            return RelayFailure.RelayUnavailable;
        }

        // ClientWebSocket reports a refused upgrade only as "Unable to connect to the remote server" (no status), so after a failure the game asks the relay why.
        //   New relay: GET /rooms/<CODE>/status (public: exists, hostConnected, full) answers "no room", "no host" and "full"; a room that can be joined is
        //   then checked for the key with a plain GET of the join address (401 = wrong key; without an upgrade it never takes a slot).
        //   Old relay (no /status: the answer is not that JSON): the upgrade probe below, as before.
        // Anything else, or no answer, is "relay unavailable".
        public static async Task<RelayFailure> ProbeJoin(RelayConfig config, string code)
        {
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) })
                {
                    var known = await TryStatus(http, config, code).ConfigureAwait(false);
                    var result = known ?? await ProbeByUpgrade(http, config, code).ConfigureAwait(false);
                    Debug.LogWarning("Relay: probe says " + result);
                    return result;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Relay: probe failed (" + RelayConnection.Redact(e, config.Key) + ")");
                return RelayFailure.RelayUnavailable;
            }
        }

        private static readonly Regex StatusField = new Regex("\"(exists|hostConnected|full)\"\\s*:\\s*(true|false)", RegexOptions.Compiled);

        // Null = the relay has no status answer (an old one): ask the old way.
        private static async Task<RelayFailure?> TryStatus(HttpClient http, RelayConfig config, string code)
        {
            using (var response = await http.GetAsync(config.Url + $"/rooms/{code}/status").ConfigureAwait(false))
            {
                if ((int)response.StatusCode == 429) return RelayFailure.TooManyTries;
                if ((int)response.StatusCode != 200) return null;
                bool exists = false, host = false, full = false, any = false;
                foreach (Match field in StatusField.Matches(await response.Content.ReadAsStringAsync().ConfigureAwait(false)))
                {
                    any = true;
                    bool value = field.Groups[2].Value == "true";
                    if (field.Groups[1].Value == "exists") exists = value; else if (field.Groups[1].Value == "hostConnected") host = value; else full = value;
                }
                if (!any) return null;
                if (!exists) return RelayFailure.RoomNotFound;
                if (!host) return RelayFailure.HostLeft;
                if (full) return RelayFailure.RoomFull;
            }
            using (var request = new HttpRequestMessage(HttpMethod.Get, config.Url + $"/rooms/{code}/join"))
            {
                request.Headers.TryAddWithoutValidation("X-Relay-Key", config.Key);
                using (var response = await http.SendAsync(request).ConfigureAwait(false))
                    return (int)response.StatusCode == 401 ? RelayFailure.WrongKey : RelayFailure.RelayUnavailable;   // 426 = the key is right, so it was the network
            }
        }

        // The old relay's way: the same request with upgrade headers. In the rare case it would succeed it takes a slot for a moment and gives it back.
        private static async Task<RelayFailure> ProbeByUpgrade(HttpClient http, RelayConfig config, string code)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, config.Url + $"/rooms/{code}/join"))
            {
                request.Headers.TryAddWithoutValidation("X-Relay-Key", config.Key);
                request.Headers.TryAddWithoutValidation("Connection", "Upgrade");
                request.Headers.TryAddWithoutValidation("Upgrade", "websocket");
                request.Headers.TryAddWithoutValidation("Sec-WebSocket-Version", "13");
                request.Headers.TryAddWithoutValidation("Sec-WebSocket-Key", Convert.ToBase64String(Guid.NewGuid().ToByteArray()));
                using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    int status = (int)response.StatusCode;
                    string body = status >= 400 ? await response.Content.ReadAsStringAsync().ConfigureAwait(false) : "";
                    return FromStatus(status, true, body);
                }
            }
        }

        // What a close of the socket means to the player.
        public static RelayFailure FromClose(int code)
        {
            switch (code)
            {
                case HostLeftCode: return RelayFailure.HostLeft;
                case ExpiredCode: case KickedCode: return RelayFailure.RoomClosed;
                case LimitCode: case TooLongCode: case TooFastCode: return RelayFailure.Removed;   // the host removed it, or the relay itself cut a line that was too long or too many
                default: return RelayFailure.RelayUnavailable;   // the relay closed, restarted or the network broke: "the relay went away"
            }
        }
    }

    public sealed class RelayHostTransport : IHostTransport
    {
        // One joiner as the host sees it. Main thread only.
        private sealed class JoinerLink : INetLink
        {
            private readonly RelayHostTransport owner;
            private readonly int id;
            private readonly Queue<string> pending = new Queue<string>();
            private bool remoteGone, overLimit, closeSent;   // the relay said the joiner left | it broke the line limit | the host already told the relay to close it

            public JoinerLink(RelayHostTransport owner, int id) { this.owner = owner; this.id = id; }

            public string CloseReason => null;

            public void Enqueue(string line) => pending.Enqueue(line);
            public void RemoteClosed() => remoteGone = true;

            public bool Read(List<string> lines, int maxLine)
            {
                while (pending.Count > 0)
                {
                    string line = pending.Dequeue();
                    if (Encoding.UTF8.GetByteCount(line) > maxLine) { overLimit = true; pending.Clear(); return false; }
                    lines.Add(line);
                }
                return !remoteGone && !overLimit;
            }

            public bool Send(string line) => !remoteGone && !closeSent && owner.connection != null && owner.connection.Send("T" + id + " " + line);

            public void Close(bool brokeLimit = false)
            {
                if (closeSent) return;
                closeSent = true;
                if (!remoteGone) owner.connection?.Send(brokeLimit || overLimit ? "K" + id + " limit" : "K" + id);   // (a joiner that is gone needs no kick; one that broke a limit is still connected and does)
                if (owner.links.TryGetValue(id, out var current) && current == this) owner.links.Remove(id);
            }
        }

        private readonly RelayConfig config;
        private readonly Dictionary<int, JoinerLink> links = new Dictionary<int, JoinerLink>();
        private RelayConnection connection;                 // main thread; null until the room is open
        private volatile RelayConnection opened;            // set by the background task
        private volatile string roomCode;
        private int failure;                                // a RelayFailure, set by either thread
        private volatile bool stopped;

        // The code to give the friends. Null until the room is open.
        public string RoomCode => roomCode;
        public RelayFailure Failure => (RelayFailure)System.Threading.Volatile.Read(ref failure);
        public string Dead => Failure == RelayFailure.None ? null : RelayText.For(Failure);

        public RelayHostTransport(RelayConfig config)
        {
            this.config = config;
            Task.Run(Open);
        }

        private void Fail(RelayFailure why) => System.Threading.Interlocked.CompareExchange(ref failure, (int)why, 0);

        private async Task Open()
        {
            Uri uri = null;
            try
            {
                string code, token;
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                {
                    http.DefaultRequestHeaders.Add("X-Relay-Key", config.Key);
                    var response = await http.PostAsync(config.Url + "/rooms", new StringContent("")).ConfigureAwait(false);
                    string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if ((int)response.StatusCode != 201) { Fail(RelayWire.FromStatus((int)response.StatusCode, false)); return; }
                    code = Field(body, "code");
                    token = Field(body, "hostToken");
                }
                if (code == null || token == null) { Fail(RelayFailure.RelayUnavailable); return; }
                var socket = new RelayConnection(config.Key, "B " + RelayConnection.KeepAlive, RelayWire.HostLinesPerSecond);
                uri = RelayWire.WebSocketUri(config.Url, $"/rooms/{code}/host?token={token}");
                await socket.ConnectAsync(uri).ConfigureAwait(false);
                opened = socket;
                if (stopped) socket.Close();   // the session ended while the room was opening
                roomCode = code;
            }
            catch (Exception e)
            {
                Fail(RelayWire.FromException(e, false));
                await RelayConnection.LogFailure("could not open a room", e, config.Key, uri ?? RelayWire.WebSocketUri(config.Url, "")).ConfigureAwait(false);
            }
        }

        private static string Field(string json, string name)
        {
            var match = Regex.Match(json, "\"" + name + "\"\\s*:\\s*\"([^\"]+)\"");
            return match.Success ? match.Groups[1].Value : null;
        }

        public bool Broadcast(string line) => connection != null && connection.Send("B " + line);

        public void Accept(List<INetLink> accepted)
        {
            if (connection == null) { connection = opened; if (connection == null) return; }
            while (connection.TryReceive(out string frame))
            {
                if (frame.Length < 2) continue;
                int id = frame[1] - '0';
                if (id < 1 || id > 3) continue;
                links.TryGetValue(id, out var link);
                switch (frame[0])
                {
                    case 'J':
                        link?.RemoteClosed();
                        link = new JoinerLink(this, id);
                        links[id] = link;
                        accepted.Add(link);
                        break;
                    case 'X':
                        if (link != null) { link.RemoteClosed(); links.Remove(id); }
                        break;
                    case 'L':
                        if (link != null && frame.Length > 3 && frame[2] == ' ')
                        {
                            string line = frame.Substring(3);
                            if (line != RelayConnection.KeepAlive) link.Enqueue(line);   // the joiner's keepalive stops here
                        }
                        break;
                }
            }
            if (!connection.Open && !connection.HasLines) Fail(RelayWire.FromClose(connection.CloseCode));
        }

        public void Stop()
        {
            stopped = true;
            (connection ?? opened)?.Close();
        }
    }

    public sealed class RelayClientTransport : IClientTransport
    {
        private sealed class HostLink : INetLink
        {
            private readonly RelayConnection connection;
            public HostLink(RelayConnection connection) { this.connection = connection; }

            public string CloseReason => connection.Open ? null : RelayText.For(RelayWire.FromClose(connection.CloseCode));

            public bool Read(List<string> lines, int maxLine)
            {
                while (connection.TryReceive(out string line))
                {
                    if (line == RelayConnection.KeepAlive) continue;   // the host's keepalive stops here
                    if (Encoding.UTF8.GetByteCount(line) > maxLine) return false;
                    lines.Add(line);
                }
                return connection.Open || connection.HasLines;
            }

            public bool Send(string line) => connection.Send(line);
            public void Close(bool brokeLimit = false) => connection.Close();
        }

        private readonly RelayConfig config;
        private volatile RelayConnection opened;
        private volatile bool stopped;
        private int failure;
        private ClientState state = ClientState.Connecting;

        public INetLink Link { get; private set; }
        public RelayFailure Failure => (RelayFailure)System.Threading.Volatile.Read(ref failure);
        public string FailureText => RelayText.For(Failure);
        public RelayFailure CloseFailure => opened == null ? Failure : RelayWire.FromClose(opened.CloseCode);

        public RelayClientTransport(RelayConfig config, string roomCode)
        {
            this.config = config;
            string code = RelayWire.NormalizeCode(roomCode);
            if (!RelayWire.IsCode(code)) { Fail(RelayFailure.RoomNotFound); return; }
            Task.Run(() => Connect(code));
        }

        private void Fail(RelayFailure why) => System.Threading.Interlocked.CompareExchange(ref failure, (int)why, 0);

        private async Task Connect(string code)
        {
            var uri = RelayWire.WebSocketUri(config.Url, $"/rooms/{code}/join");
            try
            {
                var socket = new RelayConnection(config.Key, RelayConnection.KeepAlive, RelayWire.JoinerLinesPerSecond);
                await socket.ConnectAsync(uri).ConfigureAwait(false);
                opened = socket;
                if (stopped) socket.Close();
            }
            catch (Exception e)
            {
                var why = RelayWire.FromException(e, true);
                await RelayConnection.LogFailure("could not join", e, config.Key, uri).ConfigureAwait(false);
                if (why == RelayFailure.RelayUnavailable) why = await RelayWire.ProbeJoin(config, code).ConfigureAwait(false);
                Fail(why);
            }
        }

        public ClientState Poll()
        {
            if (state != ClientState.Connecting) return state;
            if (Failure != RelayFailure.None) state = ClientState.Failed;
            else if (opened != null) { Link = new HostLink(opened); state = ClientState.Connected; }
            return state;
        }

        public void Stop() { stopped = true; opened?.Close(); }
    }
}
