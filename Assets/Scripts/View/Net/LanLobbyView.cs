using System;
using System.Linq;
using DuelChaos.Engine;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The multiplayer screens, built in code like the ModePicker (the online half is in LanLobbyView.Online.cs):
    //   1. Menu  : two tabs. "LAN": your name, 1v1 or 2v2, Host, or Join (IP + port, and the "Games found" list). "Online": a room code through the relay.
    //   2. Lobby : four chairs (two in a 1v1 game), your deck, Ready, and (host only) Start. The same for both tabs.
    //   3. Pause : during the duel, a cover "Waiting for ..." while a player is away (the host can end the game).
    // The chairs are in turn order: 1A (the host), 2A, 1B, 2B. Team 1 = 1A + 1B (left column), Team 2 = 2A + 2B (right column).
    // Decks (stop 4b): "My deck" opens the same list as a local duel's deck pick (a deck that cannot be played is a disabled row with its reason). A choice is
    // sent to the host as card codes; the host checks it and either takes it or answers with a reason, which the status line shows. The deck of the last
    // lobby is offered again.
    public partial class LanLobbyView
    {
        private const string NameKey = "DuelChaos.LanName", IpKey = "DuelChaos.LanIp", PortKey = "DuelChaos.LanPort2", JoinPortKey = "DuelChaos.LanJoinPort";
        private const int FoundSlots = 6;   // room for the most games LayoutTuning.play.foundShown allows under "Games found"

        private readonly RectTransform screen;
        private readonly Action<DuelMode> chosen;
        private GameObject root;
        private LanDiscovery discovery;
        private NetSession session;

        private TMP_InputField nameInput, ipInput, portInput, joinPortInput;   // portInput: the port to host on (under Advanced); joinPortInput: the host's port, always shown beside its IP
        private TextMeshProUGUI status;
        private readonly Button[] foundButtons = new Button[FoundSlots];

        private readonly Button[] seatButtons = new Button[LobbyState.Seats];
        private Button deckButton, readyButton, startButton;
        private bool lobbyOpen;

        private readonly DeckStore store;
        private DeckPickList deckList;
        private DeckPickModel deckModel;
        private RectTransform lobbyPanel;
        private string myDeckId = "";   // the deck I picked (empty: none yet, the first deck that can be played is offered)
        private bool refusalShown;
        private PauseOverlay pause;
        private Button mode1v1Room, mode2v2Room;   // the host's game choice in the room

        // The view of the session that is running (the duel hands the screen back to it for Play again), or null.
        public static LanLobbyView Current { get; private set; }
        public NetSession Session => session;

        // session / store: for a test, which opens the lobby of a session that already hosts. The game starts on the menu and uses the player's decks (the server mirror).
        public LanLobbyView(RectTransform screen, Action<DuelMode> chosen, NetSession session = null, DeckStore store = null)
        {
            this.screen = screen;
            this.chosen = chosen;
            this.store = store ?? new DeckStore(DeckStore.DefaultFolder);
            StartScreens.Open = StartScreen.LanMenu;
            Current = this;
            LanDiscovery.StopListener();   // (a menu that was left some other way never leaves its listener behind)
            if (session == null) { ShowMenu(); return; }
            this.session = session;
            if (session.IsOnline) WireOnline(); else Wire();
            ShowLobby();
        }

        // Play again: the duel screen is gone and the room opens again on the same session (its handlers are still wired). The decks and chairs are what they were.
        public void ReopenRoom()
        {
            pause?.Detach();
            pause = null;
            lobbyOpen = false;
            refusalShown = false;
            deckList = null;
            ShowLobby();
        }

        // ---------------------------------------------------------------- 1. menu (LanLobbyView.Menu.cs)

        // The line under the controls (menu and lobby): a reason, in danger colour, or nothing.
        public void ShowStatus(string message, bool problem = true)
        {
            if (status == null) return;
            status.text = WithQuietDetails(message ?? "");
            status.color = problem ? Ui.Theme.danger : Ui.Theme.muted;
        }

        // "sentence\nDetails: ..." shows the Details line in the muted colour under the sentence.
        private static string WithQuietDetails(string message)
        {
            int cut = message.IndexOf('\n');
            return cut < 0 ? message : message.Substring(0, cut + 1) + "<color=#" + ColorUtility.ToHtmlStringRGB(Ui.Theme.muted) + ">" + message.Substring(cut + 1) + "</color>";
        }

        private void PickFound(int slot)
        {
            if (slot >= discovery.Games.Count) return;
            ipInput.text = discovery.Games[slot].ip;
            joinPortInput.text = discovery.Games[slot].port.ToString();
            Join();
        }

        // The one listener of the menu is closed whenever this screen stops needing it.
        private void StopDiscovery()
        {
            LanDiscovery.StopListener();
            discovery = null;
        }

        private void Back()
        {
            NetSession.MenuMessage = null;
            StopDiscovery();
            ReloadScene();
        }

        // ---------------------------------------------------------------- connecting

        private string PlayerName()
        {
            string name = nameInput.text.Trim();
            if (name == "") name = "Player";
            PlayerPrefs.SetString(NameKey, name);
            return name;
        }

        private int Port() => PortOf(portInput, PortKey);
        private int JoinPort() => PortOf(joinPortInput, JoinPortKey);

        private static int PortOf(TMP_InputField field, string key)
        {
            int port = int.TryParse(field.text, out int p) && p > 0 && p < 65536 ? p : NetSession.DefaultPort;
            PlayerPrefs.SetInt(key, port);
            return port;
        }

        private void Host()
        {
            session?.Close();
            session = NetSession.Create();
            Wire();
            if (!session.Host(Port(), PlayerName(), chosenChairs))
            {
                session.Close();
                status.text = "Could not host: no free port from " + Port() + " to " + (Port() + 9) + ". Close other games and try again.";
                return;
            }
            ShowLobby();
        }

        private void Join()
        {
            string ip = ipInput.text.Trim();
            if (ip == "") { status.text = "Type the host's IP address first."; return; }
            PlayerPrefs.SetString(IpKey, ip);
            session?.Close();
            session = NetSession.Create();
            Wire();
            status.text = "Connecting...";
            session.Join(ip, JoinPort(), PlayerName());
        }

        private void Wire()
        {
            session.Changed += OnLobbyChanged;
            session.GotLobby += ShowLobby;
            session.MatchStarted += Begin;
            session.DeckRefused += message => { ShowStatus(message); refusalShown = true; };
            session.ConnectFailed += message =>
            {
                if (session != null && !session.IsOnline) ShowStatus(message);   // (an online failure says it with what to do: OnOnlineFailed)
                session?.Close();
                session = null;
            };
        }

        // ---------------------------------------------------------------- 2. lobby

        private void ShowLobby()
        {
            if (lobbyOpen) return;
            lobbyOpen = true;
            if (root != null) Ui.Discard(root);
            StopDiscovery();
            var theme = Ui.Theme;
            var size = MenuLayout.Current;
            var rect = MenuLayout.Screen(screen, "LanLobby");
            root = rect.gameObject;

            // The panel: title, how to join, the two teams side by side (two chairs each; a 1v1 game has one chair a side), my deck / Ready / Start, the status, Leave.
            int chairs = session.Lobby.chairs, chairRows = chairs / 2;
            bool codeBlock = session.IsOnline && session.IsHost;   // an online host sees the room code (large, with Copy and Share) where a LAN host sees its IPs
            float width = 2 * size.ButtonWidth + size.ColumnGap, right = size.ButtonWidth + size.ColumnGap;
            bool lanHost = session.IsHost && !session.IsOnline;   // its addresses may take two lines, and a port that is not the usual one a line of its own
            float titleH = size.LineHeight(size.Title), infoH = codeBlock ? size.ButtonHeight : (lanHost ? 3 : 2) * size.LineHeight(size.Body), headH = size.LineHeight(size.Heading), lineH = size.LineHeight(size.Body);
            var lobbyTuning = LayoutTuning.Current.lobby;
            float bh = size.ButtonHeight, seatH = lobbyTuning.chairHeight;   // a chair holds two lines (name, deck and ready)
            if (session.IsHost) titleH = Mathf.Max(titleH, bh);   // the host's 1v1 / 2v2 buttons stand in the title row
            builtChairs = chairs;
            float chairsTop = titleH + size.Gap + infoH + size.Gap + headH + 6, rowY = chairsTop + chairRows * seatH + chairRows * size.Gap;
            float height = rowY + bh + size.Gap + lineH + size.Gap + bh;
            var column = size.Column(rect, width, height, framed: false);
            lobbyPanel = (RectTransform)column.parent;

            Ui.Text(column, "Title", chairs == 2 ? "LOBBY · 1V1" : "LOBBY", size.Title, theme.text, theme.headingFont, TextAlignmentOptions.Center).rectTransform.At(0, 0, width, titleH);
            if (session.IsHost)
            {
                float modeW = lobbyTuning.modeButton;
                mode1v1Room = Ui.Button(column, "RoomMode1v1", "1v1", ButtonStyle.Neutral, () => ChooseRoomChairs(2), size.ButtonLabel);
                ((RectTransform)mode1v1Room.transform).At(0, 0, modeW, bh);
                mode2v2Room = Ui.Button(column, "RoomMode2v2", "2v2", ButtonStyle.Neutral, () => ChooseRoomChairs(LobbyState.Seats), size.ButtonLabel);
                ((RectTransform)mode2v2Room.transform).At(modeW + 8, 0, modeW, bh);
            }
            if (session.IsOnline) BuildIndicator(column, size, width, titleH);
            if (codeBlock) BuildCodeBlock(column, size, titleH + size.Gap, right);
            else
            {
                string info = session.IsOnline ? "Connected. Click a free chair to sit there."
                    : session.IsHost ? WithLoudSecondLine(LanDiscovery.HostIpsText(string.Join("   |   ", LanDiscovery.LocalIps().Take(4)), session.Port))
                    : "Connected. Click a free chair to sit there.";
                Ui.Text(column, "Info", info, size.Body, theme.muted, theme.bodyFont, TextAlignmentOptions.Center).rectTransform.At(0, titleH + size.Gap, width, infoH);
            }

            // Team 1 on the left (chairs 0 and 2), Team 2 on the right (chairs 1 and 3).
            float headY = titleH + size.Gap + infoH + size.Gap;
            Ui.Text(column, "Team1", chairs == 2 ? "PLAYER 1" : "TEAM 1", size.Heading, theme.you, theme.headingFont, TextAlignmentOptions.Center).rectTransform.At(0, headY, size.ButtonWidth, headH);
            Ui.Text(column, "Team2", chairs == 2 ? "PLAYER 2" : "TEAM 2", size.Heading, theme.foe, theme.headingFont, TextAlignmentOptions.Center).rectTransform.At(right, headY, size.ButtonWidth, headH);
            for (int seat = 0; seat < chairs; seat++)
            {
                int chair = seat;
                seatButtons[seat] = Ui.Button(column, "Seat" + seat, "", ButtonStyle.Neutral, () => session.Request("seat", chair.ToString()), size.ButtonLabel);
                ((RectTransform)seatButtons[seat].transform).At(seat % 2 == 0 ? 0 : right, chairsTop + seat / 2 * (seatH + size.Gap), size.ButtonWidth, seatH);
                OneLinePerLabel(seatButtons[seat]);
                Ui.AsPill(seatButtons[seat].GetComponent<Image>());   // seat state is a pill
            }

            deckButton = Ui.Button(column, "DeckButton", "", ButtonStyle.Neutral, OpenDeckList, size.ButtonLabel);
            ((RectTransform)deckButton.transform).At(0, rowY, size.ButtonWidth, bh);
            OneLinePerLabel(deckButton);
            float half = (size.ButtonWidth - size.Gap) / 2;
            readyButton = Ui.Button(column, "ReadyButton", "Ready", ButtonStyle.Neutral, () =>
                session.Request("ready", MySeatData()?.ready == true ? "0" : "1"), size.ButtonLabel);
            ((RectTransform)readyButton.transform).At(right, rowY, session.IsHost ? half : size.ButtonWidth, bh);
            if (session.IsHost)
            {
                startButton = Ui.Button(column, "StartButton", "Start", ButtonStyle.Primary, StartPressed, size.ButtonLabel);
                ((RectTransform)startButton.transform).At(right + half + size.Gap, rowY, half, bh);
            }

            status = Ui.Text(column, "Status", "", size.Body, theme.muted, theme.bodyFont, TextAlignmentOptions.Center);
            status.rectTransform.At(0, rowY + bh + size.Gap, width, lineH);
            ((RectTransform)Ui.Button(column, "LeaveButton", "Leave", ButtonStyle.Danger, () => session.Leave(null), size.ButtonLabel).transform)
                .At(0, rowY + bh + size.Gap + lineH + size.Gap, lobbyTuning.leaveWidth, bh);
            // Back, top left like every other screen: it leaves the room for the Play page. Escape and the Android Back key do the same (a phone too: the key
            // reader is the start screen's, which a phone otherwise does without).
            var play = LayoutTuning.Current.play;
            ((RectTransform)Ui.Button(rect, "BackButton", "Back", ButtonStyle.Neutral, BackToPlayPage, size.ButtonLabel).AsCancel().transform).At(size.Padding, size.Padding, play.backWidth, play.barHeight);
            rect.gameObject.AddComponent<StartScreenKeys>().Pressed = key => { if (key == StartKey.Back) BackToPlayPage(); };
            leaveArmed = false;
            rect.SetAsLastSibling();
            OnLobbyChanged();
            OfferFirstDeck();
        }

        private bool leaveArmed;
        public const string LeaveRunningDuel = "A duel is running. Press Back again to leave it.";

        // Leaves the room and opens the Play page again (Leave goes to the main menu). No question, except while a duel of this room runs: then the first
        // press only says so and the second one leaves. With the deck list open, Back closes the list first.
        public void BackToPlayPage()
        {
            if (session == null) return;
            if (deckList != null) { CloseDeckList(); return; }
            if (session.Started && !leaveArmed) { leaveArmed = true; ShowStatus(LeaveRunningDuel); return; }
            StartScreens.Open = StartScreen.LanMenu;
            StartScreens.RememberForReload();   // the scene reload that ends a session opens the Play page instead of the main menu
            session.Leave(null);
        }

        // "sentence\nwarning" shows the second line in the danger colour (the host's port is not the usual one).
        private static string WithLoudSecondLine(string text)
        {
            int cut = text.IndexOf('\n');
            return cut < 0 ? text : text.Substring(0, cut + 1) + "<color=#" + ColorUtility.ToHtmlStringRGB(Ui.Theme.danger) + ">" + text.Substring(cut + 1) + "</color>";
        }

        private int builtChairs;

        // The host changes the game in the room. Refused (with the reason) when a player sits in a chair that would go away.
        private void ChooseRoomChairs(int chairs)
        {
            string why = session.SetChairs(chairs);
            if (why != "") { ShowStatus(why); return; }
            PlayerPrefs.SetInt(ChairsKey, chairs);
        }

        // A name that is too long ends in an ellipsis instead of wrapping onto the next line.
        private static void OneLinePerLabel(Button button)
        {
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
        }

        private LobbySeat MySeatData()
        {
            int seat = session.MySeat;
            return seat < 0 ? null : session.Lobby.seats[seat];
        }

        // ---- my deck ----

        // A chair starts with no deck: the first deck of the player's own that can be played is offered, once the chair is mine. Nothing is sent when the player has
        // none (the deck button says so) or already picked one (a room that opens again after a duel keeps the decks).
        private void OfferFirstDeck()
        {
            var me = MySeatData();
            if (me == null || me.deckOk || myDeckId != "") return;
            var model = Model();
            int first = model.FirstValid;
            if (first >= 0) SendDeck(model.Entries[first]);
        }

        // (A model for each look: the list is read again from the store every time, so a deck changed in the builder is found out.)
        private DeckPickModel Model() => deckModel = new DeckPickModel(store);

        private void OpenDeckList()
        {
            if (deckList != null || MySeatData() == null) return;
            var model = Model();
            int current = 0;
            for (int i = 0; i < model.Entries.Count; i++)
                if (model.Entries[i].Deck.id == myDeckId) current = i;
            deckList = new DeckPickList((RectTransform)root.transform, MenuLayout.Current, Ui.Theme, "My deck", model.Entries, current, PickDeck, CloseDeckList);
            lobbyPanel.gameObject.SetActive(false);
        }

        private void CloseDeckList()
        {
            if (deckList == null) return;
            Ui.Discard(deckList.Panel);
            deckList = null;
            lobbyPanel.gameObject.SetActive(true);
        }

        // A deck that cannot be played does nothing here: its row already says why.
        private void PickDeck(int entry)
        {
            var picked = deckModel.Entries[entry];
            if (!picked.Valid) return;
            CloseDeckList();
            SendDeck(picked);
        }

        private void SendDeck(PickEntry entry)
        {
            myDeckId = entry.Deck.id;
            ShowStatus("");
            session.Request("deck", DeckWire.Encode(entry.Deck.name, entry.Deck.main, entry.Deck.extra));
        }

        private void StartPressed()
        {
            string why = session.Lobby.WhyNotStart();
            ShowStatus(why != "" ? why : session.StartMatch());
        }

        private void OnLobbyChanged()
        {
            if (!lobbyOpen || session == null || root == null) return;
            if (session.Lobby.chairs != builtChairs) { lobbyOpen = false; ShowLobby(); return; }   // the host changed the game: the chairs are drawn again
            if (refusalShown) { refusalShown = false; ShowStatus(""); }   // an old refusal goes when anything happens
            var lobby = session.Lobby;
            int mine = session.MySeat;
            if (indicator != null) RefreshIndicator();
            for (int i = 0; i < lobby.chairs; i++)
            {
                var seat = lobby.seats[i];
                string tag = DuelSetup.SeatLabel(lobby.chairs, i);
                Ui.SetLabel(seatButtons[i], seat.taken
                    ? $"{tag}  {seat.name}\n{(seat.deckName == "" ? "no deck" : seat.deckName)}  ·  {(seat.ready ? "READY" : "not ready")}"
                    : $"{tag}  free: click to sit");
                Ui.Restyle(seatButtons[i], i == mine ? ButtonStyle.Primary : seat.taken ? ButtonStyle.Disabled : ButtonStyle.Neutral);
            }
            if (mode1v1Room != null)
            {
                Ui.Restyle(mode1v1Room, lobby.chairs == 2 ? ButtonStyle.Primary : ButtonStyle.Neutral);
                Ui.Restyle(mode2v2Room, lobby.chairs == 2 ? ButtonStyle.Neutral : ButtonStyle.Primary);
            }
            if (!session.IsHost && status != null && status.text == "") ShowStatus("Waiting for the host to start.", false);
            var me = MySeatData();
            if (me != null)
            {
                Ui.SetLabel(deckButton, me.deckName == "" ? "My deck: pick one" : "My deck: " + me.deckName);
                Ui.Restyle(readyButton, me.ready ? ButtonStyle.Primary : ButtonStyle.Neutral);
            }
            if (startButton != null)
                Ui.Restyle(startButton, lobby.WhyNotStart() == "" ? ButtonStyle.Primary : ButtonStyle.Disabled);
        }

        // ---------------------------------------------------------------- 3. start

        // Called on every machine when the host pressed Start. Each one shows the board from its own chair.
        // The duel itself is still local on each machine (stub): the engine is not synced yet.
        private void Begin(MatchSetup setup)
        {
            if (!DuelSetup.TryFromMatch(setup, out var decks, out string refusal)) { session.Leave(refusal); return; }
            DuelController.PendingSetup = decks;
            DuelController.SeedOverride = setup.seed;
            DuelController.PendingMatch = setup;
            DuelController.LocalTurnIndex = session.MySeat;
            StopDiscovery();
            Ui.Discard(root);
            chosen(decks.Seats.Count == 2 ? DuelMode.Normal : DuelMode.Tag);   // two chairs = a 1v1 game; this builds the duel screen
            pause?.Detach();
            if (NetSession.Current == session) pause = new PauseOverlay(screen, session);   // above the board, so after it (a refused start has already left the session)
        }
    }

    // While a player is away the duel waits for them as long as it takes. Only the host can end the game.
    // The cover sits above the board and blocks every click, so nobody plays on.
    public class PauseOverlay
    {
        private readonly GameObject cover;
        private readonly TextMeshProUGUI text;
        private readonly NetSession session;

        public PauseOverlay(RectTransform screen, NetSession session)
        {
            this.session = session;
            var theme = Ui.Theme;
            var size = MenuLayout.Current;
            var rect = MenuLayout.Screen(screen, "LanPause", Ui.Theme.Scrim(0.85f));
            cover = rect.gameObject;
            float width = 2 * size.ButtonWidth + size.ColumnGap, textH = 2 * size.LineHeight(size.Heading);
            var column = size.Column(rect, width, textH + 2 * size.Gap + size.ButtonHeight);
            text = Ui.Text(column, "Text", "", size.Heading, theme.text, theme.bodyBold, TextAlignmentOptions.Center);
            text.rectTransform.At(0, 0, width, textH);
            if (session.IsHost)
                ((RectTransform)Ui.Button(column, "EndGameButton", "End game", ButtonStyle.Danger, session.EndGame, size.ButtonLabel).transform)
                    .At((width - size.ButtonWidth) / 2, textH + 2 * size.Gap, size.ButtonWidth, size.ButtonHeight);
            else
                Ui.Text(column, "HostHint", "Only the host can end the game.", size.Body, theme.muted, theme.bodyFont, TextAlignmentOptions.Center)
                  .rectTransform.At(0, textH + 2 * size.Gap, width, size.ButtonHeight);
            session.Changed += Refresh;
            Refresh();
        }

        public void Detach() => session.Changed -= Refresh;

        private void Refresh()
        {
            if (cover == null) return;   // the duel screen is gone (Play again)
            // A finished duel waits for nobody: the end screen has its own buttons, and a player who left it does not stop the others.
            var away = session.DuelIsOver?.Invoke() == true ? new string[0] : session.Lobby.seats.Where(s => s.away).Select(s => s.name).ToArray();
            cover.SetActive(away.Length > 0);
            if (away.Length == 0) return;
            text.text = "Game paused.\nWaiting for " + string.Join(", ", away) + "...";
            cover.transform.SetAsLastSibling();
        }
    }
}
