using System.Linq;
using System.Reflection;

namespace DuelChaos.View.Tests
{
    // An online lobby for the screen tests, without a network: a real NetSession that is made to look like a relay session (the host holds a room code, a
    // joiner has its lobby). The transports behind it point at a port nobody listens on, so nothing leaves the machine.
    internal static class OnlineRooms
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly RelayConfig Nowhere = new RelayConfig("http://127.0.0.1:1", "test-key-123");

        private static void Set(NetSession session, string name, object value)
        {
            var property = typeof(NetSession).GetProperty(name, Any);
            if (property != null) { property.GetSetMethod(true).Invoke(session, new[] { value }); return; }
            typeof(NetSession).GetField(name, Any).SetValue(session, value);
        }

        // chairs: 2 or 4. seated: how many chairs are taken (the host first). code: null = the room is still opening.
        public static NetSession Host(ScreenCoverageTests.Screens s, int chairs, int seated, string code = "K7QPM", bool openView = true)
        {
            var session = NetSession.Create("online-host");
            Set(session, "IsHost", true);
            session.Lobby.chairs = chairs;
            Fill(session, seated);
            Set(session, "relayHost", new RelayHostTransport(Nowhere));
            if (code != null) Set(session, "RoomCode", code);
            s.OnDispose(session.Close);
            if (openView) new LanLobbyView(s.Screen, _ => { }, session, s.Decks);
            return session;
        }

        public static NetSession Joiner(ScreenCoverageTests.Screens s, int chairs, int seated)
        {
            var session = NetSession.Create("online-joiner");
            session.Lobby.chairs = chairs;
            Fill(session, seated);
            Set(session, "relayClient", new RelayClientTransport(Nowhere, "K7QPM"));
            Set(session, "gotLobby", true);
            Set(session, "myClient", 101);
            s.OnDispose(session.Close);
            new LanLobbyView(s.Screen, _ => { }, session, s.Decks);
            return session;
        }

        private static void Fill(NetSession session, int seated)
        {
            var defaults = CardFactory.PlayableStarterDecks().Select(SeatDeck.From).ToArray();
            for (int i = 0; i < seated; i++) session.Lobby.Join(i == 0 ? 0 : 100 + i, i == 0 ? "Host" : "Friend" + i, defaults, false, "dev" + i);
        }

        public static void Lose(NetSession session, string message) =>
            typeof(NetSession).GetMethod("Lose", Any).Invoke(session, new object[] { message });
    }
}
