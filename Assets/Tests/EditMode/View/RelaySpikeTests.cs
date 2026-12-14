using System;
using System.Collections;
using System.Diagnostics;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DuelChaos.View.Tests
{
    // The proof that Unity can talk to the Cloudflare relay with System.Net.WebSockets.ClientWebSocket. No game code is used.
    // EXPLICIT: it needs a running relay, so it never runs in the normal suite. The relay code is not in this repository yet (it follows after the
    // first release); with a relay you host, set DUELCHAOS_RELAY_URL (http://... or https://...) and DUELCHAOS_RELAY_KEY and run this test by name.
    public class RelaySpikeTests
    {
        [Serializable] private class Created { public string code, hostToken; }

        private static string BaseUrl => Environment.GetEnvironmentVariable("DUELCHAOS_RELAY_URL") ?? "http://127.0.0.1:8787";
        private static string Key => Environment.GetEnvironmentVariable("DUELCHAOS_RELAY_KEY") ?? "spike";
        private static string WsUrl(string path) => BaseUrl.Replace("http", "ws") + path + (path.Contains("?") ? "&" : "?") + "key=" + Uri.EscapeDataString(Key);

        [UnityTest, Explicit("needs a relay server you host (the relay code is not in this repository yet; it follows after the first release): set DUELCHAOS_RELAY_URL and DUELCHAOS_RELAY_KEY")]
        public IEnumerator ClientWebSocket_CreatesARoom_Joins_AndRoundTripsLines()
        {
            var task = Task.Run(Run);
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted) throw task.Exception.GetBaseException();
        }

        private static async Task Run()
        {
            using var http = new HttpClient();
            http.DefaultRequestHeaders.Add("X-Relay-Key", Key);
            var response = await http.PostAsync(BaseUrl + "/rooms", new StringContent(""));
            Assert.AreEqual(201, (int)response.StatusCode, "create a room");
            var room = JsonUtility.FromJson<Created>(await response.Content.ReadAsStringAsync());
            Assert.AreEqual(5, room.code.Length);

            using var host = new ClientWebSocket();
            using var joiner = new ClientWebSocket();
            await host.ConnectAsync(new Uri(WsUrl($"/rooms/{room.code}/host?token={room.hostToken}")), Timeout(5));
            await joiner.ConnectAsync(new Uri(WsUrl($"/rooms/{room.code}/join")), Timeout(5));
            Assert.AreEqual(WebSocketState.Open, host.State);
            Assert.AreEqual(WebSocketState.Open, joiner.State);

            Assert.AreEqual("J1", await Receive(host), "the host is told a joiner came");

            await Send(joiner, "hello2|1|build|prints|device|Mo");
            Assert.AreEqual("L1 hello2|1|build|prints|device|Mo", await Receive(host), "joiner -> host, with the joiner id");
            await Send(host, "T1 welcome|1");
            Assert.AreEqual("welcome|1", await Receive(joiner), "host -> joiner");
            await Send(host, "B do|{\"op\":\"GoToPhase\",\"n\":3}");
            Assert.AreEqual("do|{\"op\":\"GoToPhase\",\"n\":3}", await Receive(joiner), "host -> every joiner");

            // 50 round trips joiner -> host -> joiner: the delay a lockstep command pays through the relay.
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 50; i++)
            {
                await Send(joiner, "cmd|" + i);
                Assert.AreEqual("L1 cmd|" + i, await Receive(host));
                await Send(host, "T1 do|" + i);
                Assert.AreEqual("do|" + i, await Receive(joiner));
            }
            UnityEngine.Debug.Log($"RELAYSPIKE ClientWebSocket works: 50 round trips (joiner -> host -> joiner) in {watch.ElapsedMilliseconds} ms, {watch.ElapsedMilliseconds / 50.0:0.0} ms each (local relay)");

            // The host leaves: the joiner is told with close code 4001.
            await host.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", Timeout(5));
            var buffer = new byte[256];
            var result = await joiner.ReceiveAsync(new ArraySegment<byte>(buffer), Timeout(10));
            Assert.AreEqual(WebSocketMessageType.Close, result.MessageType);
            Assert.AreEqual(4001, (int)result.CloseStatus, "host left");
        }

        private static CancellationToken Timeout(int seconds) => new CancellationTokenSource(TimeSpan.FromSeconds(seconds)).Token;

        private static Task Send(ClientWebSocket socket, string line) =>
            socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(line)), WebSocketMessageType.Text, true, Timeout(5));

        private static async Task<string> Receive(ClientWebSocket socket)
        {
            var buffer = new byte[8192];
            var text = new StringBuilder();
            var cancel = Timeout(5);
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancel);
                Assert.AreNotEqual(WebSocketMessageType.Close, result.MessageType, "the relay closed the socket: " + result.CloseStatusDescription);
                text.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            } while (!result.EndOfMessage);
            return text.ToString();
        }
    }
}
