using System;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The Online lobby: both tabs, the missing key, the failure texts, copy and share, the online settings, the end
    // screen, and the 1v1 lobby. Layout in every screen shape is covered by ScreenCoverageTests and MenuTapTargetTests (they list these screens too).
    public class OnlineLobbyViewTests
    {
        private string oldKey, oldUrl;
        private bool oldTab;
        private int oldChairs;

        [SetUp]
        public void SetUp()
        {
            oldKey = RelaySettings.Key; oldUrl = RelaySettings.Url; oldTab = LanLobbyView.OnlineTabOpen; oldChairs = PlayerPrefs.GetInt("DuelChaos.OnlineChairs", 4);
            LanLobbyView.OnlineTabOpen = false;
            LanLobbyView.ReloadScene = () => { };
            ResponseSettings.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            RelaySettings.Key = oldKey; RelaySettings.Url = oldUrl; LanLobbyView.OnlineTabOpen = oldTab; PlayerPrefs.SetInt("DuelChaos.OnlineChairs", oldChairs);
            NetSession.MenuMessage = null;
            LanLobbyView.ReloadScene = LanLobbyView.ReloadActiveScene;   // (a PlayMode run after this one must still reload the scene)
        }

        private static ScreenCoverageTests.Screens Screens(bool compact) => new ScreenCoverageTests.Screens(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact);

        private static void Settle(ScreenCoverageTests.Screens s)
        {
            foreach (var group in s.Screen.GetComponentsInChildren<CanvasGroup>(true)) PrimeTween.Tween.CompleteAll(group);
            foreach (var rect in s.Screen.GetComponentsInChildren<RectTransform>(true)) PrimeTween.Tween.CompleteAll(rect);
        }

        private static bool Has(ScreenCoverageTests.Screens s, string name) => s.Screen.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == name);
        private static Button Btn(ScreenCoverageTests.Screens s, string name) => s.Screen.GetComponentsInChildren<Button>(false).First(b => b.name == name);
        private static TextMeshProUGUI Txt(ScreenCoverageTests.Screens s, string name) => s.Screen.GetComponentsInChildren<TextMeshProUGUI>(false).First(t => t.name == name);
        private static TMP_InputField Field(ScreenCoverageTests.Screens s, string name) => s.Screen.GetComponentsInChildren<TMP_InputField>(false).First(f => f.name == name);
        private static void Click(ScreenCoverageTests.Screens s, string name) { Btn(s, name).onClick.Invoke(); Settle(s); }
        private static string Label(ScreenCoverageTests.Screens s, string name) => Btn(s, name).GetComponentInChildren<TextMeshProUGUI>().text;

        // ---- the two tabs

        [TestCase(false)]
        [TestCase(true)]
        public void TheMenuHasTwoTabsAndEachShowsItsOwnControls(bool compact)
        {
            using (var s = Screens(compact))
            {
                new LanLobbyView(s.Screen, _ => { });
                Assert.IsTrue(Has(s, "LanMenu"));
                Assert.IsTrue(Has(s, "TabLan") && Has(s, "TabOnline"));
                Assert.AreEqual("LAN", Label(s, "TabLan"));
                Assert.AreEqual(ButtonStyle.Primary, Btn(s, "TabLan").GetComponent<ButtonInfo>().Style, "the open tab is filled");
                Assert.IsTrue(Has(s, "IpInput") && !Has(s, "CodeInput"));

                Click(s, "TabOnline");
                Assert.IsTrue(Has(s, "LanMenu") && Has(s, "CodeInput") && !Has(s, "IpInput"), "one screen for both tabs");
                foreach (var name in new[] { "NameInput", "Mode1v1", "Mode2v2", "HostButton", "CodeInput", "JoinButton", "OnlineSettingsButton", "BackButton", "TabLan", "TabOnline" })
                    Assert.IsTrue(Has(s, name), name);
                Assert.AreEqual(ButtonStyle.Primary, Btn(s, "TabOnline").GetComponent<ButtonInfo>().Style);

                Click(s, "TabLan");
                Assert.IsTrue(Has(s, "LanMenu") && Has(s, "IpInput") && !Has(s, "CodeInput"), "back on the LAN tab, unchanged");
                Assert.IsNull(NetSession.Current, "switching tabs makes no session");
            }
        }

        [Test]
        public void TheGameChoiceIsOneVsOneOrTwoVsTwoAndIsKept()
        {
            using (var s = Screens(true))
            {
                LanLobbyView.OnlineTabOpen = true;
                new LanLobbyView(s.Screen, _ => { });
                Click(s, "Mode1v1");
                Assert.AreEqual(ButtonStyle.Primary, Btn(s, "Mode1v1").GetComponent<ButtonInfo>().Style);
                Assert.AreEqual(ButtonStyle.Neutral, Btn(s, "Mode2v2").GetComponent<ButtonInfo>().Style);
                Assert.AreEqual(2, PlayerPrefs.GetInt("DuelChaos.OnlineChairs"));
                Click(s, "Mode2v2");
                Assert.AreEqual(4, PlayerPrefs.GetInt("DuelChaos.OnlineChairs"));
            }
        }

        // ---- missing key and address: the buttons explain, nothing is started

        [Test]
        public void WithoutAKeyHostAndJoinSayWhatToEnterAndStartNothing()
        {
            using (var s = Screens(true))
            {
                RelaySettings.Key = "";
                LanLobbyView.OnlineTabOpen = true;
                new LanLobbyView(s.Screen, _ => { });
                Click(s, "HostButton");
                StringAssert.Contains("friends key", Txt(s, "Status").text);
                StringAssert.Contains("Online settings", Txt(s, "Status").text);
                Field(s, "CodeInput").text = "K7QPM";
                Click(s, "JoinButton");
                StringAssert.Contains("friends key", Txt(s, "Status").text);
                Assert.IsNull(NetSession.Current, "no session was made, so nothing could fail");
                StringAssert.Contains("not set", Txt(s, "KeyInfo").text);
            }
        }

        [Test]
        public void JoinWithoutACodeAsksForOne()
        {
            using (var s = Screens(true))
            {
                RelaySettings.Key = "some-key";
                LanLobbyView.OnlineTabOpen = true;
                new LanLobbyView(s.Screen, _ => { });
                Click(s, "JoinButton");
                StringAssert.Contains("5-letter room code", Txt(s, "Status").text);
                Assert.IsNull(NetSession.Current);
            }
        }

        [TestCase("k7qpm", "K7QPM")]
        [TestCase("  k7 qpm ", "K7QPM")]
        [TestCase("Join my DuelChaos room: K7QPM", "K7QPM")]
        [TestCase("join my duelchaos room: k7qpm please", "K7QPM")]
        [TestCase("Join my DuelChaos room: K7QPM", "K7QPM")]
        [TestCase("K7Q-PMX", "K7QPM")]
        [TestCase("OI01", "")]   // no O, I, 0, 1 in a code
        [TestCase("ABCDEFGH", "ABCDE")]
        [TestCase("", "")]
        public void TheCodeFieldKeepsOnlyTheRelaysLettersInUpperCaseAndTakesTheCodeOutOfAPastedInvitation(string typed, string expected)
        {
            Assert.AreEqual(expected, OnlineShare.CleanCode(typed));
            using (var s = Screens(true))
            {
                LanLobbyView.OnlineTabOpen = true;
                new LanLobbyView(s.Screen, _ => { });
                var field = Field(s, "CodeInput");
                field.text = typed;
                Assert.AreEqual(expected, field.text, "the field itself cleans what is typed or pasted");
            }
        }

        // ---- the online settings

        [TestCase(false)]
        [TestCase(true)]
        public void OnlineSettingsSaveTheAddressAndTheKeyWithoutEverShowingTheKey(bool compact)
        {
            using (var s = Screens(compact))
            {
                RelaySettings.Key = "";
                RelaySettings.Url = RelaySettings.DefaultUrl;
                LanLobbyView.OnlineTabOpen = true;
                new LanLobbyView(s.Screen, _ => { });
                Click(s, "OnlineSettingsButton");
                Assert.IsTrue(Has(s, "OnlineSettings"));
                Assert.AreEqual(RelaySettings.DefaultUrl, Field(s, "AddressInput").text, "the public relay is the default");
                StringAssert.Contains("not set", Txt(s, "L_Key").text);
                Assert.AreEqual(TMP_InputField.ContentType.Password, Field(s, "KeyInput").contentType, "the key is typed into a masked field");

                Field(s, "AddressInput").text = "relay.example.org/";
                Field(s, "KeyInput").text = "secret-key-42";
                Click(s, "SaveButton");
                Assert.AreEqual("https://relay.example.org", RelaySettings.Url);
                Assert.AreEqual("secret-key-42", RelaySettings.Key);
                Assert.AreEqual("", Field(s, "KeyInput").text, "the key is not shown after it is saved");
                StringAssert.Contains("saved (hidden)", Txt(s, "L_Key").text);
                var texts = s.Screen.GetComponentsInChildren<TextMeshProUGUI>(true).Select(t => t.text).Concat(s.Screen.GetComponentsInChildren<TMP_InputField>(true).Select(f => f.text));
                Assert.IsFalse(texts.Any(t => t.Contains("secret-key-42")), "the key is on no text of the screen");

                Click(s, "SaveButton");
                Assert.AreEqual("secret-key-42", RelaySettings.Key, "an empty key field keeps the saved key");
                Click(s, "ClearKeyButton");
                Assert.AreEqual("", RelaySettings.Key);
                StringAssert.Contains("not set", Txt(s, "L_Key").text);
                Assert.AreEqual(ButtonStyle.Disabled, Btn(s, "ClearKeyButton").GetComponent<ButtonInfo>().Style, "nothing to clear now");

                Field(s, "AddressInput").text = "  ";
                Click(s, "SaveButton");
                Assert.AreEqual(RelaySettings.DefaultUrl, RelaySettings.Url, "an empty address goes back to the public relay");
                s.Screen.GetComponentsInChildren<Button>(false).Last(b => b.name == "BackButton").onClick.Invoke();   // the panel's Back, not the menu's under it
                Settle(s);
                Assert.IsFalse(Has(s, "OnlineSettings"));
                StringAssert.Contains("not set", Txt(s, "KeyInfo").text);
            }
        }

        [Test]
        public void TheSettingsScreenOpensTheSameOnlineSettings()
        {
            using (var s = Screens(true))
            {
                var picker = new ModePicker(s.Screen, _ => { });
                picker.OpenSettings();
                Settle(s);
                Click(s, "Cat_Online");   // (Online settings stand on their own page of the Settings rail)
                Assert.AreEqual("Online settings", Label(s, "Set_Online"));
                Click(s, "Set_Online");
                Assert.IsTrue(Has(s, "OnlineSettings") && Has(s, "KeyInput") && Has(s, "AddressInput"));
                Click(s, "BackButton");
                Assert.IsFalse(Has(s, "OnlineSettings"));
                Assert.IsTrue(Has(s, "SettingsScreen"), "the settings screen is still open under it");
            }
        }

        // ---- every failure, in a plain sentence with what to do

        [Test]
        public void EveryFailureHasAPlainSentenceAndAWayForward()
        {
            foreach (RelayFailure failure in Enum.GetValues(typeof(RelayFailure)))
            {
                if (failure == RelayFailure.None) { Assert.AreEqual("", RelayText.Explain(failure)); continue; }
                string reason = RelayText.For(failure), help = RelayText.Help(failure);
                Assert.IsTrue(reason.EndsWith("."), failure + " reason is a sentence: " + reason);
                Assert.IsTrue(help.EndsWith(".") && help.Length > 10, failure + " says what to do: " + help);
                StringAssert.DoesNotContain("Exception", reason + help);
                Assert.AreEqual(reason + " " + help, RelayText.Explain(failure));
            }
            StringAssert.Contains("not available", RelayText.For(RelayFailure.RelayUnavailable));
            StringAssert.Contains("key is wrong", RelayText.For(RelayFailure.WrongKey));
            StringAssert.Contains("No room has that code", RelayText.For(RelayFailure.RoomNotFound));
            StringAssert.Contains("full", RelayText.For(RelayFailure.RoomFull));
            StringAssert.Contains("host left", RelayText.For(RelayFailure.HostLeft));
            StringAssert.Contains("closed", RelayText.For(RelayFailure.RoomClosed));
            StringAssert.Contains("Too many", RelayText.For(RelayFailure.TooManyTries));
            StringAssert.Contains("Online settings", RelayText.Help(RelayFailure.WrongKey));
        }

        // ---- the lobby

        [TestCase(false)]
        [TestCase(true)]
        public void TheOnlineHostSeesTheRoomCodeLargeWithCopyAndShare(bool compact)
        {
            using (var s = Screens(compact))
            {
                OnlineRooms.Host(s, 4, 2);
                Settle(s);
                Assert.AreEqual("K7QPM", Txt(s, "RoomCode").text);
                Assert.Greater(Txt(s, "RoomCode").fontSize, MenuLayout.Current.Heading - 1, "the code is the largest thing in the row");
                Assert.IsFalse(Has(s, "Info"), "the IPs of a LAN host are not shown");
                Click(s, "CopyButton");
                Assert.AreEqual("K7QPM", GUIUtility.systemCopyBuffer);
                StringAssert.Contains("copied", Txt(s, "Status").text);
                Click(s, "ShareButton");
                Assert.AreEqual("Join my DuelChaos room: K7QPM", GUIUtility.systemCopyBuffer, "the invitation (the share sheet opens on a phone)");
                StringAssert.Contains("Invitation copied", Txt(s, "Status").text);
            }
        }

        [Test]
        public void TheIndicatorSaysConnectingConnectedAndLost()
        {
            using (var s = Screens(true))
            {
                var session = OnlineRooms.Host(s, 4, 1, code: null);
                Settle(s);
                Assert.AreEqual(LinkState.Connecting, session.Link);
                StringAssert.Contains("Connecting", Txt(s, "Indicator").text);
                typeof(NetSession).GetProperty("RoomCode").GetSetMethod(true).Invoke(session, new object[] { "K7QPM" });
                session.Request("ready", "1");   // any lobby change refreshes the lobby
                StringAssert.Contains("Connected", Txt(s, "Indicator").text);
                Assert.AreEqual(Ui.Theme.you, Txt(s, "Indicator").color);
                session.Close();
                Assert.AreEqual(LinkState.Lost, session.Link);
            }
        }

        [Test]
        public void AJoinerSeesAnInfoLineNotACodeAndTheIndicator()
        {
            using (var s = Screens(true))
            {
                OnlineRooms.Joiner(s, 4, 2);
                Settle(s);
                Assert.IsFalse(Has(s, "RoomCode") || Has(s, "CopyButton"));
                StringAssert.Contains("Click a free chair", Txt(s, "Info").text);
                StringAssert.Contains("Connected", Txt(s, "Indicator").text);
                Assert.IsTrue(Has(s, "Seat0") && Has(s, "Seat3"));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AOneVsOneLobbyHasTwoChairsOnePerSideAndSaysSo(bool compact)
        {
            using (var s = Screens(compact))
            {
                var session = OnlineRooms.Host(s, 2, 1);
                Settle(s);
                Assert.IsTrue(Has(s, "Seat0") && Has(s, "Seat1"));
                Assert.IsFalse(Has(s, "Seat2") || Has(s, "Seat3"));
                StringAssert.Contains("1V1", Txt(s, "Title").text);
                Assert.AreEqual("PLAYER 1", Txt(s, "Team1").text);
                StringAssert.Contains("Player 2", Label(s, "Seat1"));
                Assert.AreEqual("Waiting for players (1/2 seated).", session.Lobby.WhyNotStart());
                var defaults = CardFactory.PlayableStarterDecks().Select(SeatDeck.From).ToArray();
                session.Lobby.Join(101, "Friend", defaults, false, "dev1");
                Assert.AreEqual(-1, session.Lobby.Join(102, "Third", defaults, false, "dev2"), "a full 1v1 lobby seats nobody else");
                Assert.IsFalse(session.Lobby.Move(101, 2), "chairs 3 and 4 do not exist in a 1v1 lobby");
                Assert.IsFalse(session.Lobby.Move(101, 3));
                session.Lobby.SetReady(0, true); session.Lobby.SetReady(101, true);
                Assert.AreEqual("", session.Lobby.WhyNotStart(), "two seated and ready is enough");
                Assert.IsTrue(DuelSetup.TryFromLobby(session.Lobby, 7, out var match, out string error), error);
                Assert.AreEqual(2, match.decks.Length);
                Assert.IsTrue(DuelSetup.TryFromMatch(match, out var setup, out error), error);
                Assert.AreEqual(2, setup.Seats.Count);
            }
        }

        [Test]
        public void ALanLobbyOfFourIsUnchanged()
        {
            using (var s = Screens(true))
            {
                ScreenCoverageTests.LanRoom(s);
                Settle(s);
                Assert.AreEqual("LOBBY", Txt(s, "Title").text);
                Assert.AreEqual("TEAM 1", Txt(s, "Team1").text);
                Assert.IsTrue(Has(s, "Info") && !Has(s, "RoomCode") && !Has(s, "Indicator"));
                Assert.IsTrue(Has(s, "Seat3"));
            }
        }

        // ---- the end of an online game

        [Test]
        public void ALostGameShowsTheReasonWhatToDoAndOneWayBackThatReloadsTheStartScreen()
        {
            using (var s = Screens(true))
            {
                int reloads = 0;
                LanLobbyView.ReloadScene = () => reloads++;
                var session = OnlineRooms.Joiner(s, 4, 2);
                typeof(NetSession).GetProperty("Failure").GetSetMethod(true).Invoke(session, new object[] { RelayFailure.HostLeft });
                OnlineRooms.Lose(session, RelayText.For(RelayFailure.HostLeft));
                Settle(s);
                Assert.IsTrue(session.Involuntary);
                Assert.IsTrue(Has(s, "OnlineEnd"), "an end screen, not a silent reload");
                Assert.AreEqual(0, reloads);
                Assert.AreEqual("The host left the game.", Txt(s, "Reason").text);
                StringAssert.Contains("host again", Txt(s, "Help").text);
                Assert.AreEqual(LinkState.Lost, session.Link);
                Assert.IsNull(NetSession.Current, "the session is closed");
                Click(s, "BackToStartButton");
                Assert.AreEqual(1, reloads);
            }
        }

        // Back in an online room (Jad's phone test, 2026-11-17): the same as Leave, but the reload opens the Play page.
        [TestCase(true)]
        [TestCase(false)]
        public void BackInAnOnlineRoomLeavesItForThePlayPageWithoutAnEndScreen(bool host)
        {
            using (var s = Screens(true))
            {
                int reloads = 0;
                LanLobbyView.ReloadScene = () => reloads++;
                var session = host ? OnlineRooms.Host(s, 4, 2) : OnlineRooms.Joiner(s, 4, 2);
                StartScreens.TakeResume();
                var back = s.Named("LanLobby").GetComponentsInChildren<Button>(false).First(b => b.name == "BackButton");
                back.onClick.Invoke();
                Assert.IsFalse(session.Involuntary, "the player chose to leave");
                Assert.IsFalse(Has(s, "OnlineEnd"), "no end screen");
                Assert.AreEqual(1, reloads, "one reload");
                Assert.IsNull(NetSession.Current, "the session ended");
                Assert.AreEqual(StartScreen.LanMenu, StartScreens.TakeResume(), "the reload opens the Play page");
            }
        }

        [Test]
        public void LeavingOnPurposeGoesStraightBackWithoutAnEndScreen()
        {
            using (var s = Screens(true))
            {
                int reloads = 0;
                LanLobbyView.ReloadScene = () => reloads++;
                var session = OnlineRooms.Joiner(s, 4, 2);
                Click(s, "LeaveButton");
                Assert.IsFalse(session.Involuntary);
                Assert.IsFalse(Has(s, "OnlineEnd"));
                Assert.AreEqual(1, reloads);
            }
        }

        [Test]
        public void TheOnlineViewsNeverPutTheKeyOnAnyTextOfTheLobbyOrTheMenu()
        {
            using (var s = Screens(true))
            {
                RelaySettings.Key = "never-show-me-99";
                LanLobbyView.OnlineTabOpen = true;
                new LanLobbyView(s.Screen, _ => { });
                var texts = s.Screen.GetComponentsInChildren<TextMeshProUGUI>(true).Select(t => t.text);
                Assert.IsFalse(texts.Any(t => t.Contains("never-show-me-99")));
                StringAssert.Contains("saved", Txt(s, "KeyInfo").text);
            }
        }
    }
}
