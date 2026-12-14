using System;
using System.Collections;
using System.Linq;
using System.Net.Http;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // The same path against a REAL relay. EXPLICIT: never part of the normal suite. The relay code is not in this repository yet (it follows
    // after the first release), so these tests stay parked until then; with a relay you host, set DUELCHAOS_RELAY_URL (http://... or https://...)
    // and DUELCHAOS_RELAY_KEY (raise its per-minute room limits: these tests make several rooms a minute) and run them by name.
    public class RealRelayTests : RelayDuelBase
    {
        private const string Needs = "needs a relay server you host (the relay code is not in this repository yet; it follows after the first release): set DUELCHAOS_RELAY_URL and DUELCHAOS_RELAY_KEY";

        protected override string Secret => Environment.GetEnvironmentVariable("DUELCHAOS_RELAY_KEY") ?? "spike";
        protected override RelayConfig Config => new RelayConfig(Environment.GetEnvironmentVariable("DUELCHAOS_RELAY_URL") ?? "http://127.0.0.1:8787", Secret);

        [UnityTest, Explicit(Needs)]
        public IEnumerator AFullTwoVsTwoDuelOverTheRealRelayEndsWithTheSameStateOnEveryMachine()
        {
            yield return StartDuel(false);
            yield return Play(60);
            AssertIdentical(80);
            Assert.IsNotNull(machines[0].Engine.Winner);
        }

        [UnityTest, Explicit(Needs)]
        public IEnumerator AFullOneVsOneDuelOverTheRealRelayEndsWithTheSameStateOnEveryMachine()
        {
            yield return StartDuel(true);
            yield return Play(50);
            AssertIdentical(60);
        }

        [UnityTest, Explicit(Needs)]
        public IEnumerator ReasonsOverTheRealRelay_WrongKey_NoSuchRoom_RoomFull_HostLeft()
        {
            yield return OpenRoom();
            var wrong = NewJoiner("Wrong", config: new RelayConfig(Config.Url, "not-the-key"));
            yield return Until(() => wrong.Failed != null, "wrong key refused");
            Assert.AreEqual(RelayFailure.WrongKey, wrong.Failure);
            var none = NewJoiner("None", code: "ZZZZZ");
            yield return Until(() => none.Failed != null, "no such room");
            Assert.AreEqual(RelayFailure.RoomNotFound, none.Failure);
            yield return SeatJoiners("Ana", "Bo", "Cy");
            var fourth = NewJoiner("Dee");
            yield return Until(() => fourth.Failed != null, "room full");
            Assert.AreEqual(RelayFailure.RoomFull, fourth.Failure);
            Host.Close();
            yield return Until(() => Joiners.All(j => j.EndedWith != null), "the joiners were told the host left");
            Assert.IsTrue(Joiners.All(j => j.Failure == RelayFailure.HostLeft));
        }

        [UnityTest, Explicit(Needs)]
        public IEnumerator AKeepAliveCrossesTheRealRelayWithoutReachingTheGame()
        {
            RelayConnection.KeepAliveMilliseconds = 200;
            yield return OpenRoom();
            yield return SeatJoiners("Ana");
            int hostChanges = 0;
            Host.Changed += () => hostChanges++;
            yield return new UnityEngine.WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(0, hostChanges);
            Assert.AreEqual(2, Host.Lobby.Count);
            Assert.IsNull(Joiners[0].Failed);
        }

        [UnityTest, Explicit(Needs)]
        public IEnumerator AnOversizeLineIsCutByTheRealRelayAndTheJoinerIsToldItWasRemoved()
        {
            yield return OpenRoom();
            yield return SeatJoiners("Ana", "Bo");
            Joiners[0].Session.Request("deck", new string('x', 5000));
            yield return Until(() => Joiners[0].EndedWith != null || Joiners[0].Failed != null, "Ana was removed");
            Assert.AreEqual(RelayFailure.Removed, Joiners[0].Failure);
            Assert.IsNull(Joiners[1].EndedWith, "Bo is not disturbed");
        }

        [UnityTest, Explicit(Needs)]
        public IEnumerator TheStatusAnswerAndA410GiveHostLeftForARoomWithoutAHost()
        {
            using (var http = new HttpClient())
            {
                http.DefaultRequestHeaders.Add("X-Relay-Key", Secret);
                var created = http.PostAsync(Config.Url + "/rooms", new StringContent(""));
                yield return Until(() => created.IsCompleted, "a room was created, but nobody hosts it");
                string code = System.Text.RegularExpressions.Regex.Match(created.Result.Content.ReadAsStringAsync().Result, "\"code\":\"([A-Z0-9]+)\"").Groups[1].Value;
                var status = new HttpClient().GetAsync(Config.Url + "/rooms/" + code + "/status");
                yield return Until(() => status.IsCompleted, "status answered");
                Assert.AreEqual(200, (int)status.Result.StatusCode, "the status needs no key");
                StringAssert.Contains("\"hostConnected\":false", status.Result.Content.ReadAsStringAsync().Result);
                var joiner = NewJoiner("Mo", code: code);
                yield return Until(() => joiner.Failed != null, "refused");
                Assert.AreEqual(RelayFailure.HostLeft, joiner.Failure);
            }
        }
    }
}
