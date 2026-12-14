using System;
using System.Linq;
using System.Net.Http;
using UnityEngine;

namespace DuelChaos.View
{
    // Proves in a built player (the Editor does not strip code, so tests there cannot) that HTTPS and WebSocket work: start the player with
    // -relayselfcheck (add -batchmode -nographics -logFile <path>) and read the "RELAYSELFCHECK" lines. Needs no key: the status address is public,
    // and the WebSocket attempt is expected to be refused with a clear status (401 without a key), never with a configuration error.
    public static class RelaySelfCheck
    {
        private const string Room = "AAAAA";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static async void Run()
        {
            if (!Environment.GetCommandLineArgs().Contains("-relayselfcheck")) return;
            string url = RelaySettings.DefaultUrl;
            int status = 0;
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
                using (var response = await http.GetAsync(url + "/rooms/" + Room + "/status"))
                {
                    status = (int)response.StatusCode;
                    Debug.Log("RELAYSELFCHECK http " + status + " " + await response.Content.ReadAsStringAsync());
                }
            }
            catch (Exception e) { Debug.Log("RELAYSELFCHECK http FAILED " + RelayDiagnostics.Chain(e, "")); }

            string socket;
            var uri = RelayWire.WebSocketUri(url, "/rooms/" + Room + "/join");
            try
            {
                await new RelayConnection("", RelayConnection.KeepAlive, RelayWire.JoinerLinesPerSecond).ConnectAsync(uri);
                socket = "connected (unexpected without a key)";
            }
            catch (Exception e) { socket = "refused: " + RelayDiagnostics.Chain(e, "") + " => " + RelayWire.FromException(e, true); }
            Debug.Log("RELAYSELFCHECK websocket " + socket);
            try   // Mono's ClientWebSocket never says why an upgrade was refused: a plain GET of the same address does (401 = no key)
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
                using (var response = await http.GetAsync(uri.ToString().Replace("wss://", "https://")))
                    Debug.Log("RELAYSELFCHECK join address without a key answers " + (int)response.StatusCode);
            }
            catch (Exception e) { Debug.Log("RELAYSELFCHECK join address FAILED " + RelayDiagnostics.Chain(e, "")); }
            Debug.Log("RELAYSELFCHECK " + (status == 200 ? "http OK" : "http FAIL"));
            Application.Quit();
        }
    }
}
