using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Stop 5a, the room of a game that already ran: the host picks 1v1 or 2v2 (only when the seated players fit), a joiner is told to wait for the host, and the room can be
    // opened again on the same session (ReopenRoom, what Play again does after the duel screen is gone).
    public class LanRoomTests
    {
        private static T Get<T>(ScreenCoverageTests.Screens s, string name) where T : Component => s.Screen.GetComponentsInChildren<T>(false).First(c => c.name == name);
        private static bool Has(ScreenCoverageTests.Screens s, string name) => s.Screen.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == name);

        private static void Settle(ScreenCoverageTests.Screens s)
        {
            foreach (var rect in s.Screen.GetComponentsInChildren<RectTransform>(true)) PrimeTween.Tween.CompleteAll(rect);
        }

        [TearDown]
        public void TearDown() => NetSession.Current?.Close();

        private static NetSession HostWithThree()
        {
            var session = NetSession.Create("room-host");
            Assert.IsTrue(session.Host(32000 + new System.Random().Next(0, 900), "Host"));
            var decks = CardFactory.PlayableStarterDecks().Select(SeatDeck.From).ToArray();
            for (int i = 1; i < 4; i++) session.Lobby.Join(100 + i, "Player" + i, decks, false, "dev" + i);
            return session;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheHostSwitchesTheGameInTheRoomOnlyWhenTheSeatedPlayersFit(bool compact)
        {
            using (var screens = new ScreenCoverageTests.Screens(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact))
            {
                var session = HostWithThree();
                var view = new LanLobbyView(screens.Screen, _ => { }, session);
                Settle(screens);
                Assert.IsTrue(Has(screens, "RoomMode1v1") && Has(screens, "RoomMode2v2"));
                Assert.AreEqual(ButtonStyle.Primary, Get<Button>(screens, "RoomMode2v2").GetComponent<ButtonInfo>().Style);

                Get<Button>(screens, "RoomMode1v1").onClick.Invoke();
                StringAssert.Contains("sits in chair", Get<TextMeshProUGUI>(screens, "Status").text, "three players are seated: 1v1 does not fit");
                Assert.AreEqual(4, session.Lobby.chairs);

                session.Lobby.seats[2].Clear();
                session.Lobby.seats[3].Clear();
                Get<Button>(screens, "RoomMode1v1").onClick.Invoke();
                Settle(screens);
                Assert.AreEqual(2, session.Lobby.chairs);
                Assert.AreEqual("LOBBY · 1V1", Get<TextMeshProUGUI>(screens, "Title").text, "the room is drawn again for two chairs");
                Assert.IsFalse(Has(screens, "Seat2"));
                Assert.AreEqual(ButtonStyle.Primary, Get<Button>(screens, "RoomMode1v1").GetComponent<ButtonInfo>().Style);
            }
        }

        [Test]
        public void AJoinerSeesNoModeButtonsAndIsToldToWaitForTheHost()
        {
            using (var screens = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var session = NetSession.Create("room-joiner");   // (not hosting: this machine is a joiner)
                session.Lobby.Join(1, "Me", CardFactory.PlayableStarterDecks().Select(SeatDeck.From).ToArray(), false, "dev-me");
                new LanLobbyView(screens.Screen, _ => { }, session);
                Settle(screens);
                Assert.IsFalse(Has(screens, "RoomMode1v1"));
                Assert.IsFalse(Has(screens, "StartButton"));
                StringAssert.Contains("Waiting for the host", Get<TextMeshProUGUI>(screens, "Status").text);
            }
        }

        [Test]
        public void TheRoomOpensAgainOnTheSameSession()
        {
            using (var screens = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var session = HostWithThree();
                var view = new LanLobbyView(screens.Screen, _ => { }, session);
                Settle(screens);
                Assert.AreSame(view, LanLobbyView.Current);
                Assert.AreSame(session, view.Session);
                Ui.Discard(screens.Screen.Find("LanLobby").gameObject);   // (the duel screen is cleared away)
                Assert.IsFalse(Has(screens, "LanLobby"));
                view.ReopenRoom();
                Settle(screens);
                Assert.IsTrue(Has(screens, "LanLobby") && Has(screens, "StartButton"));
                Assert.AreSame(session, NetSession.Current);
            }
        }
    }
}
