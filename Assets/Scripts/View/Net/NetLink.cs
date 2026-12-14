using System.Collections.Generic;

namespace DuelChaos.View
{
    // One open connection to one peer, as NetSession sees it: lines in, lines out. Polled from the main thread only.
    public interface INetLink
    {
        // Appends the lines that arrived. False = the connection is closed (or broke maxLine, the byte limit of one line): the caller drops it.
        // Lines that arrived before the close are still delivered by the call that returns false.
        bool Read(List<string> lines, int maxLine);
        bool Send(string line);
        void Close(bool brokeLimit = false);   // brokeLimit: the host is dropping a peer for sending too much (the relay tells that peer why)
        // Why a closed link is closed, as text for the player. Null = the transport has no better reason than the session's own default.
        string CloseReason { get; }
    }

    // The host side: accepts players.
    public interface IHostTransport
    {
        // Appends the connections that arrived since the last call.
        void Accept(List<INetLink> accepted);
        // One send for every player (lockstep lines). False = this transport has no broadcast: send to each link.
        bool Broadcast(string line);
        // Non-null once the transport is dead (the relay went away); null while it works or when it cannot die.
        string Dead { get; }
        void Stop();
    }

    public enum LinkState { Connecting, Connected, Lost }

    public enum ClientState { Connecting, Connected, Failed }

    // The client side: connects to the host.
    public interface IClientTransport
    {
        // Polled every frame until Connected or Failed.
        ClientState Poll();
        INetLink Link { get; }       // valid when Connected
        string FailureText { get; }  // valid when Failed
        void Stop();
    }
}
