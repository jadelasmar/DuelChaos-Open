using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The online half of the multiplayer screens: the Online tab rows (room code and Join, the relay settings; the screen is LanLobbyView.Menu.cs),
    // the room code block and the connection indicator of the lobby, and what happens when an online game ends. The chairs, the deck pick, Ready and Start are the LAN lobby's own (ShowLobby), the same for both tabs.
    public partial class LanLobbyView
    {
        private const string ChairsKey = "DuelChaos.OnlineChairs";

        public static bool OnlineTabOpen;   // the tab last shown; kept over a scene reload for a new screen shape
        // What ends an online game back at the start screen. A test seam: a test that replaces it MUST put ReloadActiveScene back (Play mode keeps statics between runs).
        public static Action ReloadScene = ReloadActiveScene;
        public static void ReloadActiveScene() => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSeams() => ReloadScene = ReloadActiveScene;   // domain reload is off: a replaced seam would outlive its test run

        private TMP_InputField codeInput;
        private Button mode1v1, mode2v2;
        private TextMeshProUGUI indicator, relayInfo, keyInfo;
        private Image indicatorDot;
        private int chosenChairs = PlayerPrefs.GetInt(ChairsKey, LobbyState.Seats) == 2 ? 2 : LobbyState.Seats;

        // "Relay: duelchaos-relay.example.org" and whether a key is saved. Never the key.
        private static string RelayLine()
        {
            string url = RelaySettings.Url;
            int at = url.IndexOf("://", StringComparison.Ordinal);
            return $"Relay: {(at >= 0 ? url.Substring(at + 3) : url)}";
        }

        private static string KeyLine() => "Friends key: " + (RelaySettings.Key == "" ? "not set" : "saved");

        private void OpenOnlineSettings()
        {
            if (root == null) return;
            OnlineSettingsPanel.Open((RectTransform)root.transform, () => { if (relayInfo != null) { relayInfo.text = RelayLine(); keyInfo.text = KeyLine(); } });
        }

        // The Online buttons never fail silently: with no address or key they say what to enter.
        private bool OnlineReady(out RelayConfig config)
        {
            config = RelaySettings.Current;
            if (config.Complete) return true;
            ShowStatus(RelaySettings.Key == "" ? "The friends key is missing. Tap Online settings and enter the key your friend gave you." : RelayText.Explain(RelayFailure.NotConfigured));
            return false;
        }

        private void HostOnline()
        {
            if (!OnlineReady(out var config)) return;
            session?.Close();
            session = NetSession.Create();
            WireOnline();
            if (!session.HostOnline(PlayerName(), config, chosenChairs)) return;   // (OnlineFailed has said why)
            ShowStatus("Opening a room...", false);
        }

        private void JoinOnline()
        {
            string code = OnlineShare.CleanCode(codeInput.text);
            if (code.Length != 5) { ShowStatus("Type the 5-letter room code first."); return; }
            if (!OnlineReady(out var config)) return;
            session?.Close();
            session = NetSession.Create();
            WireOnline();
            ShowStatus("Connecting...", false);
            session.JoinOnline(code, PlayerName(), config);
        }

        private void WireOnline()
        {
            Wire();
            session.ReloadOnLeave = false;   // an online game ends on a screen that says why (OnEnded)
            session.RoomOpened += _ => ShowLobby();
            session.OnlineFailed += OnOnlineFailed;
            session.Ended += OnEnded;
        }

        // Before the lobby: the reason and what to do, on the menu's status line. After it, the end screen (OnEnded) says it.
        private void OnOnlineFailed(RelayFailure failure)
        {
            if (lobbyOpen) { RefreshIndicator(); return; }
            ShowStatus(RelayText.Explain(failure));
            session?.Close();
            session = null;
        }

        private void OnEnded(string message)
        {
            if (!session.Involuntary) { ReloadScene(); return; }   // the player left or ended it: straight back to the start screen
            string help = session.EndHelp;
            RefreshIndicator();
            new OnlineEndScreen(screen, message, help, ReloadScene);
        }

        // ---- the lobby's online parts

        // The room code (large) with Copy and Share, in the row where a LAN host sees its IPs.
        private void BuildCodeBlock(RectTransform column, MenuLayout size, float y, float right)
        {
            string code = session.RoomCode;
            Ui.Text(column, "RoomCode", code, size.Title, Ui.Theme.text, Ui.Theme.displayFont, TextAlignmentOptions.MidlineLeft).rectTransform.At(0, y, size.ButtonWidth, size.ButtonHeight);
            float half = (size.ButtonWidth - size.Gap) / 2;
            ((RectTransform)Ui.Button(column, "CopyButton", "Copy", ButtonStyle.Secondary, () => { OnlineShare.Copy(code); ShowStatus("Code copied.", false); }, size.ButtonLabel).transform)
                .At(right, y, half, size.ButtonHeight);
            ((RectTransform)Ui.Button(column, "ShareButton", "Share", ButtonStyle.Secondary, () =>
                ShowStatus(OnlineShare.Share(code) ? "" : "Invitation copied. Paste it into a message.", false), size.ButtonLabel).transform)
                .At(right + half + size.Gap, y, half, size.ButtonHeight);
        }

        private void BuildIndicator(RectTransform column, MenuLayout size, float width, float titleH)
        {
            float dot = Mathf.Round(size.Body * 0.7f), gap = Mathf.Round(size.Body * 0.4f);   // the status light stands after the words, at the right edge
            indicator = Ui.Text(column, "Indicator", "", size.Body, Ui.Theme.muted, Ui.Theme.bodyFont, TextAlignmentOptions.MidlineRight);
            indicator.rectTransform.At(width - size.ButtonWidth / 2, 0, size.ButtonWidth / 2 - dot - gap, titleH);
            indicatorDot = Ui.Image(column, "IndicatorDot", Ui.Theme.muted, Ui.Theme.iconDot);
            indicatorDot.raycastTarget = false;
            indicatorDot.rectTransform.At(width - dot, (titleH - dot) / 2, dot, dot);
            RefreshIndicator();
        }

        private void RefreshIndicator()
        {
            if (indicator == null || session == null) return;
            var theme = Ui.Theme;
            switch (session.Link)
            {
                case LinkState.Connecting: indicator.text = "Connecting"; indicator.color = theme.muted; break;
                case LinkState.Connected: indicator.text = "Connected"; indicator.color = theme.you; break;
                default: indicator.text = "Connection lost"; indicator.color = theme.danger; break;
            }
            indicatorDot.color = indicator.color;
        }
    }
}
