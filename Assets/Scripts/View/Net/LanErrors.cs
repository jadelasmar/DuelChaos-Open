using System;
using System.Net.Sockets;

namespace DuelChaos.View
{
    // What a player reads when joining a LAN game fails (Jad, 2026-11-16): one short sentence that names no network product, and under it a "Details" line with
    // the technical reason for debugging. Pure functions, so a test can feed them any exception.
    public static class LanErrors
    {
        public const string CannotReach = "Can't reach the host. Check that both devices are on the same Wi-Fi and that the host has pressed Host.";

        // The message and its Details line, one under the other (the lobby shows the second line in a quieter colour).
        public static string Failure(Exception error, bool timedOut, string ip, int port) => CannotReach + "\n" + Details(error, timedOut, ip, port);

        // A join that gets no answer at all, while the host is there and the address is right, is nearly always this (Jad's phone test, 2026-11-17: ping worked, the
        // join timed out). The game cannot change it and does not say it can: it only names it.
        public const string TimeoutNote = "No answer. On a Windows host the firewall blocks the game while its network profile is Public.";

        // "Details: refused (192.168.1.20:27777)": the address and port that were tried and what the socket said, in the words of a person who has to debug it.
        public static string Details(Exception error, bool timedOut, string ip, int port)
        {
            string where = $"{ip}:{port}";
            if (timedOut) return $"Details: timed out ({where}). {TimeoutNote}";
            switch (Unwrap(error))
            {
                case SocketException socket when socket.SocketErrorCode == SocketError.TimedOut: return $"Details: timed out ({where}). {TimeoutNote}";
                case SocketException socket: return $"Details: {Reason(socket.SocketErrorCode)} ({where})";
                case FormatException _:
                case ArgumentException _: return $"Details: bad address ({where})";
                case null: return $"Details: connection closed ({where})";
                case Exception other: return $"Details: {other.GetType().Name} ({where})";
            }
        }

        // The host was reached and said no, or said nothing: its message, with a Details line that names the address and the reason (wrong version, no answer to
        // the join message, refused). A message that already has its Details line stays as it is.
        public static string Refused(string message, string where)
        {
            if (string.IsNullOrEmpty(message) || message.Contains("\n")) return message;
            string reason = message == LanHandshake.OldHostMessage ? "connected, but no answer to the join message"
                          : LanHandshake.IsVersionRefusal(message) ? "wrong version" : "refused by the host";
            return $"{message}\nDetails: {reason} ({where})";
        }

        private static string Reason(SocketError code)
        {
            switch (code)
            {
                case SocketError.ConnectionRefused: return "refused";
                case SocketError.HostUnreachable:
                case SocketError.NetworkUnreachable: return "no route";
                case SocketError.AddressNotAvailable:
                case SocketError.HostNotFound:
                case SocketError.TryAgain:
                case SocketError.NoData:
                case SocketError.AddressFamilyNotSupported: return "bad address";
                default: return code.ToString();
            }
        }

        // A faulted connect task wraps the real error in an AggregateException.
        private static Exception Unwrap(Exception error)
        {
            while (error is AggregateException aggregate && aggregate.InnerExceptions.Count > 0) error = aggregate.InnerExceptions[0];
            return error;
        }
    }
}
