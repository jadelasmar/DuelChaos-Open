#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DuelChaos.View.PlayTests
{
    // The duel screen does not exist until a duel begins. These tests load the real scene the way a player does (no StartMode, no seed), look at what exists in
    // the menu state, and start a duel from every way in: hot-seat 1v1 and 2v2, the Card Lab, a LAN game, and an online game over the fake relay.
    public class MenuStatePlayTests : RelayRig
    {
        private const string Scene = "Assets/Scenes/Duel1v1.unity";
        private static readonly string[] DuelScreenObjects = { "BoardTilt", "BoardFlat", "FxTilt", "Banners" };

        private string savedUrl, savedKey;
        private TempDecks account;   // nobody plays signed out: the menu is behind the sign-in, so every test signs in a fake player first

        [SetUp]
        public void MenuSetUp()
        {
            account = TempDecks.WithStarterDecks();
            // Play mode keeps statics between runs: an EditMode fixture that stubbed this seam and did not put it back makes every online Leave a silent no-op.
            Assert.AreEqual((System.Action)LanLobbyView.ReloadActiveScene, LanLobbyView.ReloadScene, "an earlier test left LanLobbyView.ReloadScene stubbed");
            DuelController.SeedOverride = null;
            DuelController.StartMode = null;
            DuelController.PendingSetup = null;
            DuelController.LocalTurnIndex = -1;
            DuelController.EffectsEnabled = false;
            DuelController.SkipOpeningDeal = true;
            DuelController.StandbySeconds = 0;
            DuelController.PhaseWindowsEnabled = false;
            LanLobbyView.OnlineTabOpen = false;
            StartScreens.TakeResume();
            savedUrl = RelaySettings.Url;
            savedKey = RelaySettings.Key;
        }

        [TearDown]
        public void MenuTearDown()
        {
            RelaySettings.Url = savedUrl;
            RelaySettings.Key = savedKey;
            DuelController.SeedOverride = null;
            DuelController.StartMode = null;
            DuelController.PendingSetup = null;
            DuelController.LocalTurnIndex = -1;
            DuelController.EffectsEnabled = true;
            DuelController.SkipOpeningDeal = false;
            DuelController.StandbySeconds = 0.5f;
            DuelController.PhaseWindowsEnabled = true;
            LanLobbyView.OnlineTabOpen = false;
            if (NetSession.Current != null) NetSession.Current.Close();
            account?.Dispose();
        }

        private static IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        private static DuelController Controller => Object.FindFirstObjectByType<DuelController>();
        private static T[] Active<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        private static bool Exists(string name) => Active<RectTransform>().Any(r => r.name == name);
        private static Button ButtonNamed(string name) => Active<Button>().Where(b => b.name == name && b.gameObject.activeInHierarchy).OrderBy(b => b.transform.GetSiblingIndex()).LastOrDefault();

        private static void Click(string name)
        {
            var button = ButtonNamed(name);
            Assert.IsNotNull(button, "a button named " + name);
            button.onClick.Invoke();
        }

        private static void AssertMenuState()
        {
            Assert.IsNull(Controller.LiveEngine, "no engine");
            Assert.IsFalse(Controller.enabled, "the controller does no per-frame work");
            foreach (string name in DuelScreenObjects) Assert.IsFalse(Exists(name), name + " exists in the menu state");
            Assert.IsTrue(Exists(MenuScreen.BackdropName), "the opaque menu backdrop");
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, Active<Canvas>().First(c => c.isRootCanvas).renderMode, "no camera pass for the canvas");
            Assert.IsNull(Ui.PointerCamera, "no tilt camera");
            Assert.IsFalse(Active<MonoBehaviour>().Any(m => m != null && m.GetType().Name == "Volume"), "no bloom volume");
            Assert.IsFalse(Active<DevStatsOverlay>().Any() || Active<DebugPanel>().Any(), "no debug panels");
            Assert.AreEqual(PowerPolicy.MenuFps, PowerPolicy.Current.Fps);
        }

        private static void AssertDuelState(DuelMode mode)
        {
            Assert.IsNotNull(Controller.LiveEngine, "the duel began");
            Assert.AreEqual(mode, Controller.Mode);
            Assert.IsTrue(Controller.enabled);
            foreach (string name in DuelScreenObjects) Assert.IsTrue(Exists(name), name + " was built");
            Assert.IsFalse(Exists(MenuScreen.BackdropName), "the menu backdrop is gone");
            Assert.IsFalse(Exists("ModePicker"), "no start screen over the duel");
            Assert.AreEqual(PowerPolicy.DuelFps, PowerPolicy.Current.Fps);
            Assert.IsTrue(PowerPolicy.Current.KeepAwake);
        }

        [UnityTest]
        public IEnumerator TheMenuStateHasNoDuelScreenAndRunsNothingOfTheController()
        {
            yield return Load();
            AssertMenuState();
            Assert.IsTrue(Exists("ModePicker"));
            Assert.IsFalse(PowerPolicy.Current.KeepAwake, "the normal screen timeout in a menu");
        }

        [UnityTest]
        public IEnumerator MovingBetweenMenuScreensNeverShowsTheDuelScreen()
        {
            yield return Load();
            Click("Row_decks");
            yield return null;
            Assert.IsTrue(Exists("DeckBuilder"), "the deck builder opened");
            AssertMenuState();
            Assert.IsFalse(Exists("ModePicker"));
        }

        // Jad's phone test (2026-11-17): Back in a room leaves it and the reload opens the Play page, not the main menu.
        [UnityTest]
        public IEnumerator BackInALanRoomLeavesItAndOpensThePlayPageAgain()
        {
            yield return Load();
            Click("Row_play");
            yield return null;
            Assert.IsTrue(Exists("LanMenu"), "the Play page");
            Click("HostButton");
            yield return Until(() => Exists("LanLobby"), "the room of a LAN host");
            Assert.IsNotNull(NetSession.Current);
            Click("BackButton");
            yield return Until(() => Exists("LanMenu") && !Exists("LanLobby"), "the Play page after the reload");
            Assert.IsNull(NetSession.Current, "the session ended");
            Assert.IsFalse(Exists("ModePicker"), "not the main menu");
            AssertMenuState();
        }

        private static IEnumerator StartFromPicker(string row, string pickStart)
        {
            Click("Row_" + row);
            yield return null;
            if (pickStart != null)
            {
                Assert.IsNull(Controller.LiveEngine, "the deck pick comes first");
                AssertMenuState();
                Click(pickStart);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheMenuHasNoLocalDuelEntries()
        {
            yield return Load();
            Assert.IsFalse(Exists("Entry_pass1v1") || Exists("Entry_pass2v2"), "no hot-seat: a game is LAN or online");
            Assert.IsTrue(Exists("Entry_" + StartRows.Play) && Exists("Entry_" + StartRows.Decks) && Exists("Entry_" + StartRows.Settings));
        }

        [UnityTest]
        public IEnumerator TheCardLabStartsFromTheMenu()
        {
            yield return Load();
            yield return StartFromPicker(StartRows.Lab, null);
            AssertDuelState(DuelMode.Test);
        }

        [UnityTest]
        public IEnumerator ADuelThatStartsWithAModeBuildsTheScreenAtOnce()
        {
            DuelController.StartMode = DuelMode.Normal;
            DuelController.PendingSetup = account.Setup(0, 1);   // (a Normal duel has no deck of its own)
            yield return Load();
            AssertDuelState(DuelMode.Normal);
        }

        [UnityTest]
        public IEnumerator TheEndOfADuelReturnsToACleanMenu()
        {
            DuelController.StartMode = DuelMode.Normal;
            DuelController.PendingSetup = account.Setup(0, 1);
            yield return Load();
            DuelController.StartMode = null;   // (the next load is the menu)
            AssertDuelState(DuelMode.Normal);
            var engine = Controller.LiveEngine;
            Controller.Send(e => e.Surrender(engine.TurnOrder[0].Team));
            yield return null;
            for (int i = 0; i < 30 && ButtonNamed("NewDuelButton") == null; i++) yield return null;
            Click("NewDuelButton");
            yield return null;
            yield return null;
            yield return null;
            AssertMenuState();
            Assert.IsTrue(Exists("ModePicker"));
            Assert.IsFalse(PowerPolicy.Current.KeepAwake);
        }

        [UnityTest]
        public IEnumerator ARefusedDuelStaysInTheMenuState()
        {
            var codes = SmokeDecks.Main();
            DuelController.PendingSetup = new DuelSetup(Enumerable.Range(0, 2).Select(i => new SeatDeck { Id = "x", Name = "Tiny " + i, Main = codes.Take(12).ToList() }));
            DuelController.StartMode = DuelMode.Normal;
            yield return Load();
            AssertMenuState();
            Assert.IsTrue(Exists("ModePicker"));
        }

        [UnityTest]
        public IEnumerator TheRedStatusLineUnderTheLogoClearsAfterAboutSixSeconds()
        {
            NetSession.MenuMessage = "The host left the game.";
            yield return Load();
            string Tagline() => Active<TextMeshProUGUI>().First(t => t.name == "Tagline").text;
            Assert.AreEqual("The host left the game.", Tagline());
            float shown = Time.realtimeSinceStartup;
            for (float end = shown + 60f; Tagline() != ModePicker.DefaultTagline && Time.realtimeSinceStartup < end;) yield return null;   // (a condition, not a fixed time: a busy machine is slow)
            Assert.AreEqual(ModePicker.DefaultTagline, Tagline());
            Assert.GreaterOrEqual(Time.realtimeSinceStartup - shown, StatusLineTimer.Seconds - 0.5f, "it stayed until the time was up");
        }

        // ---- LAN and online: the session lives in the menu state and goes into the duel ----

        [UnityTest]
        public IEnumerator ALanGameStartsFromTheLobbyAndTheSessionSurvivesIntoTheDuel()
        {
            PlayerPrefs.SetInt("DuelChaos.OnlineChairs", 4);   // the menu remembers the last game choice (1v1 or 2v2)
            yield return Load();
            LanLobbyView.OnlineTabOpen = false;
            Click("Row_play");
            yield return null;
            Click("HostButton");
            yield return null;
            var host = NetSession.Current;
            Assert.IsNotNull(host, "the lobby made a session");
            Assert.IsTrue(PowerPolicy.Current.KeepAwake, "an open session keeps the screen awake in the menu too");
            Assert.AreEqual(PowerPolicy.MenuFps, PowerPolicy.Current.Fps);
            AssertNoDuelScreen();

            var joinerMatches = new System.Collections.Generic.List<MatchSetup>();
            var joiners = new[] { "Ana", "Bo", "Cy" }.Select(name =>
            {
                var session = NewSession("device-" + name);
                session.MatchStarted += match => joinerMatches.Add(match);
                session.Join("127.0.0.1", host.Port, name);
                return session;
            }).ToList();
            NetSession.Current = host;   // (each Create makes its session the current one; the game's own session is the host's)
            yield return Until(() => host.Lobby.Count == 4 && joiners.All(j => j.Lobby.Count == 4), "four seated");
            foreach (var j in joiners) j.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "everyone ready");
            Assert.AreEqual("", host.StartMatch());
            yield return Until(() => Controller.LiveEngine != null, "the duel began on the host");

            AssertDuelState(DuelMode.Tag);
            Assert.AreSame(host, NetSession.Current, "the session survived the move into the duel");
            Assert.AreEqual(0, DuelController.LocalTurnIndex);
            Assert.IsTrue(Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(r => r.name == "LanPause"),
                          "the pause cover was made (it is hidden until a player is away, and then puts itself above the board)");
            yield return Until(() => joinerMatches.Count == 3, "every joiner got the same start");
            Assert.IsTrue(joinerMatches.All(m => m.seed == joinerMatches[0].seed), "one seed everywhere");
            // The same start on every machine: an engine made from a joiner's start message deals the same cards as the host's.
            Assert.IsTrue(DuelSetup.TryFromMatch(joinerMatches[0], out var setup, out string error), error);
            var other = DuelBuilder.MakeEngine(DuelMode.Tag, setup, joinerMatches[0].seed);
            other.Start();
            for (int seat = 0; seat < 4; seat++)
                CollectionAssert.AreEqual(Controller.LiveEngine.TurnOrder[seat].Hand.Select(c => c.Name), other.TurnOrder[seat].Hand.Select(c => c.Name), "opening hand of seat " + seat);
        }

        [UnityTest]
        public IEnumerator AnOnlineGameOverTheFakeRelayStartsFromTheLobbyAndTheSessionSurvivesIntoTheDuel()
        {
            RelaySettings.Url = Relay.Url;
            RelaySettings.Key = Relay.Key;
            yield return Load();
            LanLobbyView.OnlineTabOpen = true;   // the lobby opens on the tab used last
            Click("Row_play");
            yield return null;
            Assert.IsTrue(LanLobbyView.OnlineTabOpen);
            Click("Mode1v1");
            Click("HostButton");
            var host = NetSession.Current;
            Assert.IsNotNull(host);
            yield return Until(() => host.RoomCode != null, "the room opened");
            Assert.IsTrue(PowerPolicy.Current.KeepAwake, "hosting keeps the screen awake in the menu");
            AssertNoDuelScreen();

            var player = NewJoiner("Ana", host.RoomCode);
            NetSession.Current = host;
            yield return Until(() => player.GotLobby, "the friend is in the lobby");
            yield return Until(() => host.Lobby.Count == 2, "two seated");
            player.Session.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "both ready");
            Assert.AreEqual("", host.StartMatch());
            yield return Until(() => Controller.LiveEngine != null, "the duel began on the host");

            AssertDuelState(DuelMode.Normal);
            Assert.AreSame(host, NetSession.Current);
            Assert.AreEqual(0, DuelController.LocalTurnIndex);
            yield return Until(() => player.Match != null, "the friend got the start");
            Assert.AreEqual(2, player.Match.decks.Length);
        }

        // ---- Play again (Stop 5a): the real duel screen of a LAN / online host, from the end screen back to the room and into a second duel ----

        private IEnumerator HostOnlineDuel(System.Action<NetSession> got)
        {
            RelaySettings.Url = Relay.Url;
            RelaySettings.Key = Relay.Key;
            yield return Load();
            LanLobbyView.OnlineTabOpen = true;
            Click("Row_play");
            yield return null;
            Click("Mode1v1");
            Click("HostButton");
            var host = NetSession.Current;
            yield return Until(() => host.RoomCode != null, "the room opened");
            var player = NewJoiner("Ana", host.RoomCode);
            NetSession.Current = host;
            yield return Until(() => player.GotLobby && host.Lobby.Count == 2, "two seated");
            joiner = player;
            got(host);
            player.Session.Request("ready", "1");
            host.Request("ready", "1");
            yield return Until(() => host.Lobby.WhyNotStart() == "", "both ready");
            Assert.AreEqual("", host.StartMatch());
            yield return Until(() => Controller.LiveEngine != null, "the duel began on the host");
        }

        private Player joiner;

        [UnityTest]
        public IEnumerator PlayAgainBringsTheHostBackToTheRoomOnTheSameSessionWithNoDuelScreenAndTheSecondDuelStarts()
        {
            NetSession host = null;
            yield return HostOnlineDuel(h => host = h);
            string code = host.RoomCode;
            var seeds = new System.Collections.Generic.List<int> { joiner.Match.seed };
            for (int round = 1; round <= 2; round++)
            {
                var engine = Controller.LiveEngine;
                engine.Surrender(engine.TurnOrder[0].Team);
                yield return Until(() => engine.IsOver, "the duel ended");
                yield return Until(() => ButtonNamed("NewDuelButton") != null && ButtonNamed("LeaveButton") != null, "the end screen has both buttons");
                Assert.AreEqual("Play again", ButtonNamed("NewDuelButton").GetComponentInChildren<TextMeshProUGUI>().text);
                Assert.AreEqual("Leave", ButtonNamed("LeaveButton").GetComponentInChildren<TextMeshProUGUI>().text);

                Click("NewDuelButton");
                yield return Until(() => Controller.LiveEngine == null && Exists("LanLobby"), "back in the room");
                AssertNoDuelScreen();
                Assert.AreSame(host, NetSession.Current, "the same session");
                Assert.AreEqual(code, host.RoomCode, "the same room code");
                Assert.AreEqual(2, host.Lobby.Count, "Ana is still seated: nobody reconnected");
                Assert.IsFalse(host.Started);
                yield return Until(() => !joiner.Session.Started && joiner.Session.Lobby.Count == 2, "Ana is back in the room too");
                Assert.IsNotNull(ButtonNamed("StartButton"), "the host can start again");

                joiner.Session.Request("ready", "1");
                host.Request("ready", "1");
                yield return Until(() => host.Lobby.WhyNotStart() == "", "ready again");
                Assert.AreEqual("", host.StartMatch());
                yield return Until(() => Controller.LiveEngine != null && !Controller.LiveEngine.IsOver, "the next duel began");
                Assert.IsTrue(Controller.enabled);
                Assert.AreSame(host, NetSession.Current);
                yield return Until(() => joiner.Match != null && joiner.Match.seed != seeds.Last(), "a new seed reached Ana");
                seeds.Add(joiner.Match.seed);
            }
        }

        [UnityTest]
        public IEnumerator LeaveOnTheEndScreenEndsTheSessionAndOpensTheMenu()
        {
            NetSession host = null;
            yield return HostOnlineDuel(h => host = h);
            var engine = Controller.LiveEngine;
            engine.Surrender(engine.TurnOrder[0].Team);
            yield return Until(() => ButtonNamed("LeaveButton") != null, "the end screen");
            Click("LeaveButton");
            yield return null;
            yield return null;
            float end = Time.realtimeSinceStartup + 30f;
            while (!Exists("ModePicker") && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(Exists("ModePicker"), "timed out waiting for: the menu is open | " + LeaveDiagnostics());
            Assert.IsNull(NetSession.Current, "the session ended");
        }

        // What a hang after Leave needs to be understood: the scene, the controller, the session and the last log lines (the rig's own text lists the first ones).
        // The failure that showed up as "timed out waiting for the menu" after an EditMode run: with the reload seam stubbed (as three EditMode fixtures once left it),
        // Leave closes the session and tells the lobby it ended, but nothing reloads the scene, so the duel screen stays and the menu never opens.
        [UnityTest]
        public IEnumerator LeaveWithTheReloadSeamStubbedClosesTheSessionButNeverOpensTheMenu()
        {
            NetSession host = null;
            yield return HostOnlineDuel(h => host = h);
            var real = LanLobbyView.ReloadScene;
            int reloads = 0;
            LanLobbyView.ReloadScene = () => reloads++;
            try
            {
                var engine = Controller.LiveEngine;
                engine.Surrender(engine.TurnOrder[0].Team);
                yield return Until(() => ButtonNamed("LeaveButton") != null, "the end screen");
                Click("LeaveButton");
                float end = Time.realtimeSinceStartup + 2f;
                while (Time.realtimeSinceStartup < end) yield return null;
                Assert.IsNull(NetSession.Current, "the session ended");
                Assert.AreEqual(1, reloads, "Leave asked for exactly one reload");
                Assert.IsFalse(Exists("ModePicker"), "nothing reloaded the scene, so the menu did not open: " + LeaveDiagnostics());
                Assert.IsNotNull(Controller.LiveEngine, "the duel screen is still there");
            }
            finally { LanLobbyView.ReloadScene = real; }
        }

        private string LeaveDiagnostics()
        {
            var controller = Controller;
            string logs;
            lock (Logs) logs = string.Join(" / ", Logs.Skip(System.Math.Max(0, Logs.Count - 8)));
            return $"scene={SceneManager.GetActiveScene().name} scenes={SceneManager.sceneCount} controller={(controller == null ? "none" : $"enabled={controller.enabled} engine={controller.LiveEngine != null}")} " +
                   $"session={(NetSession.Current != null)} menuMessage={NetSession.MenuMessage} listeners={Active<LanDiscovery>().Length} sessions={Active<NetSession>().Length} lastLogs: {logs}";
        }

        private static void AssertNoDuelScreen()
        {
            foreach (string name in DuelScreenObjects) Assert.IsFalse(Exists(name), name + " exists in the lobby");
            Assert.IsNull(Controller.LiveEngine);
            Assert.IsFalse(Controller.enabled);
        }
    }
}
#endif
