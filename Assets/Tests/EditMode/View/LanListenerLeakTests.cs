using System.Linq;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The LAN menu listens for games on the network with ONE LanDiscovery ("LanListener") and one UDP socket on port 47777 (Jad, 2026-11-10: the test scene held hundreds
    // of them). Opening, refreshing and leaving the menu must never leave a second one, and leaving it must give the port back.
    public class LanListenerLeakTests
    {
        private bool oldTab;

        [SetUp]
        public void SetUp()
        {
            oldTab = LanLobbyView.OnlineTabOpen;
            LanLobbyView.OnlineTabOpen = false;
            LanLobbyView.ReloadScene = () => { };
            ResponseSettings.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            LanDiscovery.StopListener();
            LanLobbyView.OnlineTabOpen = oldTab;
            NetSession.MenuMessage = null;
            LanLobbyView.ReloadScene = LanLobbyView.ReloadActiveScene;   // (a PlayMode run after this one must still reload the scene)
            NetSession.Current?.Close();
        }

        private static int Listeners() => Object.FindObjectsByType<LanDiscovery>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(d => d.name == "LanListener");

        // True when nothing holds the discovery port: a socket that does not share it can take it.
        private static bool PortIsFree()
        {
            try
            {
                using (new UdpClient(new IPEndPoint(IPAddress.Any, LanDiscovery.Port))) return true;
            }
            catch (SocketException) { return false; }
        }

        private static void Settle(ScreenCoverageTests.Screens s)
        {
            foreach (var group in s.Screen.GetComponentsInChildren<CanvasGroup>(true)) PrimeTween.Tween.CompleteAll(group);
            foreach (var rect in s.Screen.GetComponentsInChildren<RectTransform>(true)) PrimeTween.Tween.CompleteAll(rect);
        }

        private static void Click(ScreenCoverageTests.Screens s, string name) { s.Screen.GetComponentsInChildren<Button>(false).First(b => b.name == name).onClick.Invoke(); Settle(s); }

        [Test]
        public void OpeningAndLeavingTheLanMenuTwentyTimesNeverLeavesMoreThanOneListenerAndNoSocket()
        {
            Assume.That(PortIsFree(), "something else on this PC holds the LAN discovery port");
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                for (int i = 0; i < 20; i++)
                {
                    new LanLobbyView(s.Screen, _ => { });   // the menu opens again on the same screen, as a refresh or a rebuild does
                    Settle(s);
                    Assert.AreEqual(1, Listeners(), $"open {i}: one listener");
                    Assert.IsFalse(PortIsFree(), $"open {i}: the listener holds the port");
                    Click(s, "TabOnline");   // the Online tab has no use for it
                    Assert.AreEqual(0, Listeners(), $"open {i}: the Online tab closes it");
                    Assert.IsTrue(PortIsFree(), $"open {i}: and gives the port back");
                    Click(s, "TabLan");
                    Assert.AreEqual(1, Listeners(), $"open {i}: the LAN tab listens again, once");
                    Click(s, "BackButton");
                    Assert.AreEqual(0, Listeners(), $"open {i}: Back closes it");
                    Assert.IsTrue(PortIsFree(), $"open {i}: no socket is left");
                }
            }
        }

        [Test]
        public void ASecondMenuOnTheSameScreenReplacesTheListenerOfTheFirst()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                new LanLobbyView(s.Screen, _ => { });
                new LanLobbyView(s.Screen, _ => { });   // (the first one was abandoned)
                new LanLobbyView(s.Screen, _ => { });
                Assert.AreEqual(1, Listeners());
            }
            LanDiscovery.StopListener();
            Assert.AreEqual(0, Listeners());
        }
    }
}
