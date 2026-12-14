using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Stop 4a and 4b: the multiplayer menu is one full screen for both tabs (the rows stay where they are), its inputs look like inputs, the selected tab and game are
    // shown, and 1v1 can be picked on every tab in both layouts (the LAN tab had no game choice at all: a LAN host could only open four chairs).
    public class LanMenuTests
    {
        private bool oldTab;
        private int oldChairs, oldPort;

        [SetUp]
        public void SetUp()
        {
            oldTab = LanLobbyView.OnlineTabOpen; oldChairs = PlayerPrefs.GetInt("DuelChaos.OnlineChairs", 4); oldPort = PlayerPrefs.GetInt("DuelChaos.LanPort2", NetSession.DefaultPort);
            LanLobbyView.OnlineTabOpen = false;
            LanLobbyView.ReloadScene = () => { };
            ResponseSettings.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            LanLobbyView.OnlineTabOpen = oldTab; PlayerPrefs.SetInt("DuelChaos.OnlineChairs", oldChairs); PlayerPrefs.SetInt("DuelChaos.LanPort2", oldPort);
            NetSession.MenuMessage = null;
            LanLobbyView.ReloadScene = LanLobbyView.ReloadActiveScene;   // (a PlayMode run after this one must still reload the scene)
            NetSession.Current?.Close();
        }

        private static ScreenCoverageTests.Screens Screens(bool compact) => new ScreenCoverageTests.Screens(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact);

        private static void Settle(ScreenCoverageTests.Screens s)
        {
            foreach (var group in s.Screen.GetComponentsInChildren<CanvasGroup>(true)) PrimeTween.Tween.CompleteAll(group);
            foreach (var rect in s.Screen.GetComponentsInChildren<RectTransform>(true)) PrimeTween.Tween.CompleteAll(rect);
        }

        private static T Get<T>(ScreenCoverageTests.Screens s, string name) where T : Component => s.Screen.GetComponentsInChildren<T>(false).First(c => c.name == name);
        private static bool Has(ScreenCoverageTests.Screens s, string name) => s.Screen.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == name);
        private static ButtonStyle Style(ScreenCoverageTests.Screens s, string name) => Get<Button>(s, name).GetComponent<ButtonInfo>().Style;
        private static void Click(ScreenCoverageTests.Screens s, string name) { Get<Button>(s, name).onClick.Invoke(); Settle(s); }

        private static void Open(ScreenCoverageTests.Screens s, bool online)
        {
            LanLobbyView.OnlineTabOpen = online;
            new LanLobbyView(s.Screen, _ => { });
            Settle(s);
        }

        // Where each row sits in the safe area.
        private static string Where(ScreenCoverageTests.Screens s, params string[] names) =>
            string.Join(" ", names.Select(n => { var r = s.Rig.InRoot(Get<RectTransform>(s, n)); return $"{n}:{r.x:0.#},{r.y:0.#},{r.width:0.#},{r.height:0.#}"; }));

        [TestCase(false)]
        [TestCase(true)]
        public void BothTabsAreOneScreenAndTheRowsStayWhereTheyAre(bool compact)
        {
            using (var s = Screens(compact))
            {
                Open(s, false);
                var root = s.Named("LanMenu");
                string[] shared = { "BackButton", "Title", "TabLan", "TabOnline", "NameInput", "Mode1v1", "Mode2v2", "HostButton", "Status", "Content" };
                string before = Where(s, shared);
                var size = Get<RectTransform>(s, "Content").sizeDelta;
                var join = s.Rig.InRoot(Get<RectTransform>(s, "JoinButton"));
                var field = s.Rig.InRoot(Get<RectTransform>(s, "IpInput"));

                Click(s, "TabOnline");
                Assert.AreSame(root, s.Named("LanMenu"), "the screen is not built again");
                Assert.AreEqual(before, Where(s, shared), "the rows do not move or resize on the other tab");
                Assert.AreEqual(size, Get<RectTransform>(s, "Content").sizeDelta, "the scrolling column is as high on both tabs");
                Assert.AreEqual(join, s.Rig.InRoot(Get<RectTransform>(s, "JoinButton")), "Join is in the same place on both tabs");
                var code = s.Rig.InRoot(Get<RectTransform>(s, "CodeInput"));
                Assert.AreEqual(new Vector2(field.xMin, field.yMin), new Vector2(code.xMin, code.yMin), "the room code starts where the host IP does");
                Assert.AreEqual(field.height, code.height, "and is as high");
                Assert.Greater(code.width, field.width, "it also takes the room of the port, which a room code does not have");
                Assert.Less(code.xMax, join.xMin, "and ends before Join");
                Assert.IsFalse(Has(s, "Panel"), "no box or border around the menu");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheSelectedTabAndGameAreFilledAndTheOthersNeutral(bool compact)
        {
            using (var s = Screens(compact))
            {
                Open(s, false);
                Assert.AreEqual("LAN", Get<Button>(s, "TabLan").GetComponentInChildren<TextMeshProUGUI>().text);
                Assert.AreEqual(ButtonStyle.Primary, Style(s, "TabLan"));
                Assert.AreEqual(ButtonStyle.Neutral, Style(s, "TabOnline"));
                Click(s, "TabOnline");
                Assert.AreEqual(ButtonStyle.Neutral, Style(s, "TabLan"));
                Assert.AreEqual(ButtonStyle.Primary, Style(s, "TabOnline"));
                Click(s, "Mode1v1");
                Assert.AreEqual(ButtonStyle.Primary, Style(s, "Mode1v1"));
                Assert.AreEqual(ButtonStyle.Neutral, Style(s, "Mode2v2"));
                Click(s, "Mode2v2");
                Assert.AreEqual(ButtonStyle.Neutral, Style(s, "Mode1v1"));
                Assert.AreEqual(ButtonStyle.Primary, Style(s, "Mode2v2"));
            }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void OneVsOneAndTwoVsTwoCanBePickedOnEveryTab(bool online, bool compact)
        {
            using (var s = Screens(compact))
            {
                Open(s, online);
                Click(s, "Mode1v1");
                Assert.AreEqual(2, PlayerPrefs.GetInt("DuelChaos.OnlineChairs"));
                Assert.AreEqual(ButtonStyle.Primary, Style(s, "Mode1v1"));
                Click(s, "Mode2v2");
                Assert.AreEqual(4, PlayerPrefs.GetInt("DuelChaos.OnlineChairs"));
                Assert.AreEqual(ButtonStyle.Primary, Style(s, "Mode2v2"));
                Click(s, "Mode1v1");
                Click(s, online ? "TabLan" : "TabOnline");
                Assert.AreEqual(ButtonStyle.Primary, Style(s, "Mode1v1"), "the choice is the screen's, so it is still there on the other tab");
            }
        }

        [TestCase(false, 2)]
        [TestCase(false, 4)]
        [TestCase(true, 2)]
        [TestCase(true, 4)]
        public void AGameHostedOnTheLanTabHasTheChairsOfTheChosenGame(bool compact, int chairs)
        {
            using (var s = Screens(compact))
            {
                Open(s, false);
                Click(s, chairs == 2 ? "Mode1v1" : "Mode2v2");
                Assert.IsFalse(Has(s, "PortInput"), "the port is under a collapsed Advanced");
                Click(s, "AdvancedButton");
                Get<TMP_InputField>(s, "PortInput").text = (32000 + new System.Random().Next(0, 900)).ToString();
                Click(s, "HostButton");
                Assert.IsNotNull(NetSession.Current, "hosting opened a session");
                Assert.AreEqual(chairs, NetSession.Current.Lobby.chairs);
                Assert.IsTrue(Has(s, "LanLobby"), "the lobby is open");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InputsLookLikeInputsAndTheFocusedOneHasTheFocusColour(bool compact)
        {
            using (var s = Screens(compact))
            {
                Open(s, false);
                var theme = Ui.Theme;
                var name = Get<TMP_InputField>(s, "NameInput");
                var edge = name.GetComponent<Image>();
                Assert.AreEqual(theme.line, edge.color, "a 1 px line edge");
                Assert.AreEqual(theme.well, name.transform.Find("Fill").GetComponent<Image>().color, "a dark well");
                Assert.AreEqual("Your name", ((TMP_Text)name.placeholder).text);
                Assert.AreEqual("Host IP", ((TMP_Text)Get<TMP_InputField>(s, "IpInput").placeholder).text);
                name.onSelect.Invoke("");
                Assert.AreEqual(theme.focus, edge.color, "focus: orange edge");
                name.onDeselect.Invoke("");
                Assert.AreEqual(theme.line, edge.color);
                Click(s, "TabOnline");
                var code = Get<TMP_InputField>(s, "CodeInput");
                Assert.AreEqual("Room code, e.g. K7Q2M", ((TMP_Text)code.placeholder).text);
                Assert.AreEqual(TouchScreenKeyboardType.ASCIICapable, code.keyboardType);
                code.text = "k7q-2m9x";
                Assert.AreEqual("K7Q2M", code.text, "upper case, the allowed letters, 5 at most");
            }
        }

        [Test]
        public void NothingSaysSameNetworkAnyMore()
        {
            foreach (bool online in new[] { false, true })
                using (var s = Screens(true))
                {
                    Open(s, online);
                    Assert.IsFalse(s.Screen.GetComponentsInChildren<TextMeshProUGUI>(true).Any(t => t.text.Contains("Same network")));
                }
        }
    }
}
