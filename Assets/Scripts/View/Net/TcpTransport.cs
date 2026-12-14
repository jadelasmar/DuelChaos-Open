using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace DuelChaos.View
{
    // The LAN connection of one peer on a plain TCP socket: one text line per "\n".
    public sealed class TcpLink : INetLink
    {
        private static readonly byte[] chunk = new byte[4096];   // main thread only

        private readonly TcpClient tcp;
        private readonly NetworkStream stream;
        private readonly List<byte> bytes = new List<byte>();

        public TcpLink(TcpClient tcp) { this.tcp = tcp; stream = tcp.GetStream(); }

        public string CloseReason => null;

        // Reads what has arrived. Returns false when the other side has closed the connection or has broken a limit: more than maxLine bytes
        // without a line end, which would grow without end. At most MaxBytesPerPump are read at a time, so a flood costs the same every frame.
        public bool Read(List<string> lines, int maxLine)
        {
            try
            {
                int budget = NetSession.MaxBytesPerPump;
                while (budget > 0 && stream.DataAvailable)
                {
                    int n = stream.Read(chunk, 0, Math.Min(chunk.Length, budget));
                    if (n == 0) return false;
                    budget -= n;
                    for (int i = 0; i < n; i++) bytes.Add(chunk[i]);
                }
                int end;
                while ((end = bytes.IndexOf((byte)'\n')) >= 0)
                {
                    if (end > maxLine) return false;
                    lines.Add(Encoding.UTF8.GetString(bytes.GetRange(0, end).ToArray()));
                    bytes.RemoveRange(0, end + 1);
                }
                if (bytes.Count > maxLine) return false;
                // Readable but nothing to read = the other side has closed.
                return !(tcp.Client.Poll(0, SelectMode.SelectRead) && tcp.Available == 0);
            }
            catch (Exception) { return false; }
        }

        public bool Send(string text)
        {
            try
            {
                var data = Encoding.UTF8.GetBytes(text + "\n");
                stream.Write(data, 0, data.Length);
                return true;
            }
            catch (Exception) { return false; }   // the next Read notices the closed connection
        }

        public void Close(bool brokeLimit = false) { try { tcp.Close(); } catch (Exception) { } }
    }

    public sealed class TcpHostTransport : IHostTransport
    {
        private const int PortTries = 10;

        // Play mode can leave a listener behind (domain reload is off, and a scene that ends badly may skip OnDestroy), and then every later
        // Host says "port in use". So the last listener is remembered here and closed at the start of every Play and before every new Host.
        private static TcpListener lastListener;

        private TcpListener listener;
        public int Port { get; private set; }

        public string Dead => null;
        public bool Broadcast(string line) => false;

        public static void StopLast()
        {
            if (lastListener != null) Debug.Log("LAN: closing the listener on port " + ((IPEndPoint)lastListener.LocalEndpoint).Port);
            try { lastListener?.Stop(); } catch (Exception) { }
            lastListener = null;
        }

        // Listens on the wanted port, or on the next free one (up to 9 higher): a port can stay taken by a socket that an earlier Play session
        // left behind, and "could not host" must never stop a game.
        public bool Start(int port)
        {
            StopLast();
            for (int tries = 0; tries < PortTries && listener == null; tries++)
            {
                try
                {
                    var attempt = new TcpListener(IPAddress.Any, port + tries);
                    attempt.Start();
                    listener = attempt;
                    Port = port + tries;
                }
                catch (Exception e) { Debug.LogWarning($"LAN host: port {port + tries} is taken ({e.Message}), trying the next one."); }
            }
            if (listener == null) return false;
            lastListener = listener;
            Debug.Log("LAN: hosting on port " + Port);
            return true;
        }

        public void Accept(List<INetLink> accepted)
        {
            try
            {
                while (listener != null && listener.Pending())
                {
                    var tcp = listener.AcceptTcpClient();
                    tcp.NoDelay = true;
                    accepted.Add(new TcpLink(tcp));
                }
            }
            catch (InvalidOperationException)
            {
                listener = null;   // the listener was stopped under us (see lastListener): there is nothing to accept any more
            }
        }

        public void Stop()
        {
            if (listener != null) Debug.Log("LAN: session closed, listener on port " + Port + " stopped");
            try { listener?.Stop(); } catch (Exception) { }
            listener = null;
        }
    }

    public sealed class TcpClientTransport : IClientTransport
    {
        public const string CannotReach = LanErrors.CannotReach;
        private const float ConnectSeconds = 10f;

        private readonly string ip;
        private readonly int port;
        private readonly TcpClient tcp;
        private readonly Task connecting;
        private readonly float deadline;
        private ClientState state = ClientState.Connecting;

        public INetLink Link { get; private set; }
        public string FailureText { get; private set; }

        public TcpClientTransport(string ip, int port)
        {
            this.ip = ip;
            this.port = port;
            try
            {
                tcp = new TcpClient { NoDelay = true };
                connecting = tcp.ConnectAsync(ip, port);
                deadline = Time.unscaledTime + ConnectSeconds;
            }
            catch (Exception e)
            {
                Debug.LogWarning("LAN join failed: " + e.Message);
                Fail(e, false);
            }
        }

        public ClientState Poll()
        {
            if (state != ClientState.Connecting) return state;
            if (connecting.IsFaulted) Fail(connecting.Exception, false);
            else if (connecting.IsCompleted && !tcp.Connected) Fail(null, false);
            else if (connecting.IsCompleted) { Link = new TcpLink(tcp); state = ClientState.Connected; }
            else if (Time.unscaledTime > deadline) { Stop(); Fail(null, true); }
            return state;
        }

        // The text is the plain sentence and, under it, the technical reason (LanErrors).
        private void Fail(Exception error, bool timedOut)
        {
            state = ClientState.Failed;
            FailureText = LanErrors.Failure(error, timedOut, ip, port);
            if (error != null) Debug.LogWarning("LAN join failed: " + error.GetBaseException().Message);
        }

        public void Stop() { try { tcp?.Close(); } catch (Exception) { } }
    }
}
