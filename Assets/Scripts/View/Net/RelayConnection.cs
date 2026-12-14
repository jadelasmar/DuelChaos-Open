using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DuelChaos.View
{
    // One WebSocket to the relay: one text message = one line. Two background loops (receive, send) talk to the main thread
    // through two queues, so NetSession keeps its rule that everything happens in Update. The friends key goes out only as a request header, never in
    // the address, and never in a log line (Redact).
    public sealed class RelayConnection
    {
        public const string KeepAlive = "~";    // a line that carries nothing: the transports drop it before any game code sees it
        public const int MaxFrame = 65536 + 16; // the longest host line plus the relay's own prefix
        private const int ConnectMs = 10000, KeepAliveMs = 20000, CloseMs = 3000;

        private readonly ClientWebSocket socket = new ClientWebSocket();
        private readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>(), outbox = new ConcurrentQueue<string>();
        private readonly SemaphoreSlim wake = new SemaphoreSlim(0);
        private readonly CancellationTokenSource cancel = new CancellationTokenSource();
        private readonly string key, keepAliveFrame;
        private readonly int linesPerSecond;
        private int closeCode;          // 0 = open; otherwise the WebSocket close code (1006 = the connection broke without one)
        private volatile bool closing;

        public static int KeepAliveMilliseconds = KeepAliveMs;   // a test shortens it

        public RelayConnection(string key, string keepAliveFrame, int linesPerSecond)
        {
            this.key = key;
            this.keepAliveFrame = keepAliveFrame;
            this.linesPerSecond = linesPerSecond;
        }

        public bool Open => Volatile.Read(ref closeCode) == 0;
        public int CloseCode => Volatile.Read(ref closeCode);
        public bool TryReceive(out string line) => inbox.TryDequeue(out line);
        public bool HasLines => !inbox.IsEmpty;

        public async Task ConnectAsync(Uri uri)
        {
            socket.Options.SetRequestHeader("X-Relay-Key", key);
            RelayDiagnostics.Apply(socket.Options);
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token))
            {
                timeout.CancelAfter(ConnectMs);
                await socket.ConnectAsync(uri, timeout.Token).ConfigureAwait(false);
            }
            var receiving = Task.Run(ReceiveLoop);
            var sending = Task.Run(SendLoop);
            _ = Task.WhenAll(receiving, sending).ContinueWith(_ => { try { socket.Dispose(); } catch (Exception) { } });
        }

        public bool Send(string frame)
        {
            if (closing || !Open) return false;
            outbox.Enqueue(frame);
            wake.Release();
            return true;
        }

        // Sends what is queued, then closes the socket politely (the relay tells the joiners "host left" when it is the host's). Never blocks.
        public void Close()
        {
            if (closing) return;
            closing = true;
            cancel.CancelAfter(CloseMs);
            try { wake.Release(); } catch (ObjectDisposedException) { }
        }

        private void Finish(int code)
        {
            Interlocked.CompareExchange(ref closeCode, code == 0 ? 1005 : code, 0);
            try { wake.Release(); } catch (ObjectDisposedException) { }
        }

        private async Task ReceiveLoop()
        {
            var buffer = new byte[MaxFrame];
            try
            {
                while (!cancel.IsCancellationRequested)
                {
                    int n = 0;
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, n, buffer.Length - n), cancel.Token).ConfigureAwait(false);
                        if (result.MessageType == WebSocketMessageType.Close) { Finish((int)(result.CloseStatus ?? WebSocketCloseStatus.Empty)); socket.Abort(); return; }
                        n += result.Count;
                        if (!result.EndOfMessage && n == buffer.Length) { Finish(1009); socket.Abort(); return; }
                    } while (!result.EndOfMessage);
                    if (result.MessageType == WebSocketMessageType.Text) inbox.Enqueue(Encoding.UTF8.GetString(buffer, 0, n));
                }
            }
            catch (Exception) { Finish(1006); }
        }

        private async Task SendLoop()
        {
            // The relay cuts a host that sends more than 400 lines in a second; a returning player is sent the whole command history in one burst,
            // so the lines go out at a steady pace instead (the order stays).
            var clock = Stopwatch.StartNew();
            var pacer = new RelaySendPacer(linesPerSecond, () => clock.ElapsedMilliseconds);
            try
            {
                while (true)
                {
                    if (!outbox.TryDequeue(out string frame))
                    {
                        if (closing || !Open) break;
                        if (await wake.WaitAsync(KeepAliveMilliseconds, cancel.Token).ConfigureAwait(false)) continue;
                        frame = keepAliveFrame;   // nothing was sent for a while: a phone's network cuts an idle socket
                    }
                    int wait = pacer.NextDelay();
                    if (wait > 0) await Task.Delay(wait, cancel.Token).ConfigureAwait(false);
                    await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(frame)), WebSocketMessageType.Text, true, cancel.Token).ConfigureAwait(false);
                }
                if (closing && socket.State == WebSocketState.Open) await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", cancel.Token).ConfigureAwait(false);
            }
            catch (Exception) { Finish(1006); }
        }

        // The text of an exception with the key taken out, for a log line.
        public static string Redact(Exception e, string key, Uri uri = null) =>
            RelayDiagnostics.Chain(e, key) + (uri == null ? "" : " | relay " + RelayDiagnostics.Where(uri));

        // The warning for a failed connect: the whole exception chain, then which step breaks (DNS, TCP, TLS). Never throws.
        public static async Task LogFailure(string what, Exception e, string key, Uri uri)
        {
            UnityEngine.Debug.LogWarning("Relay: " + what + " (" + Redact(e, key, uri) + ")");
            string report = await RelayDiagnostics.Probe(uri, key).ConfigureAwait(false);
            UnityEngine.Debug.LogWarning("Relay: " + report);
        }
    }
}
