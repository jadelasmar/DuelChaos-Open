using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The LAN lobby lets each player pick a deck from their own (the server mirror of a fake signed-in account: valid decks only), shows each chair's deck and
    // sync state, and says why a deck was refused. The view runs on a real host session (NetSession.Host on a free port); the other chairs are filled in the lobby itself.
    public class LanLobbyViewTests
    {
        private sealed class Room : IDisposable
        {
            public readonly ScreenCoverageTests.Screens Screens;
            public readonly NetSession Session;
            public readonly LanLobbyView View;
            public readonly DeckStore Store;
            public readonly TempDecks Account;

            public Room(bool compact, int w = 0, int h = 0, bool notch = false, Action<Room> prepare = null)
            {
                Account = TempDecks.WithStarterDecks();   // (revision 0: the other chairs of the room hold none either, so the sync rule passes)
                Store = new DeckStore(DeckStore.DefaultFolder);
                Screens = new ScreenCoverageTests.Screens(w > 0 ? w : compact ? 1280 : 1920, h > 0 ? h : compact ? 720 : 1080, notch, compact);
                ResponseSettings.ResetForTests();
                Session = NetSession.Create("room-host");
                Assert.IsTrue(Session.Host(31000 + new System.Random().Next(0, 900), "Host"));
                var defaults = Account.Decks.Select(SeatDeck.From).ToArray();
                for (int i = 1; i < 4; i++) Session.Lobby.Join(100 + i, "Player" + i, defaults, false, "dev" + i);
                prepare?.Invoke(this);
                View = new LanLobbyView(Screens.Screen, _ => { }, Session, Store);
                Settle();
            }

            public SavedDeck Own(string name, int main = 40)
            {
                var deck = new SavedDeck { id = DeckStore.NewId(), name = name, main = Account.Decks[0].main.Take(main).ToList() };
                Assert.AreEqual("", Store.Save(deck));
                return deck;
            }

            public Transform Lobby => Screens.Screen.Find("LanLobby");
            public void Settle()
            {
                foreach (var group in Screens.Screen.GetComponentsInChildren<CanvasGroup>(true)) PrimeTween.Tween.CompleteAll(group);
                foreach (var rect in Screens.Screen.GetComponentsInChildren<RectTransform>(true)) PrimeTween.Tween.CompleteAll(rect);
            }

            public bool Has(string name) => Lobby != null && Lobby.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == name);
            public RectTransform Rect(string name) => Lobby.GetComponentsInChildren<RectTransform>(false).First(r => r.name == name);
            public TextMeshProUGUI Text(string name) => Lobby.GetComponentsInChildren<TextMeshProUGUI>(false).First(t => t.name == name);
            public Button Button(string name) => Lobby.GetComponentsInChildren<Button>(false).First(b => b.name == name);
            public string LabelOf(string name) => Button(name).GetComponentInChildren<TextMeshProUGUI>().text;
            public ButtonStyle StyleOf(string name) => Button(name).GetComponent<ButtonInfo>().Style;
            public void Click(string name) { Button(name).onClick.Invoke(); Settle(); }
            public LobbySeat Mine => Session.Lobby.seats[0];

            public void Dispose()
            {
                Session.Close();
                Screens.Dispose();
                Account.Dispose();
            }
        }

        // ---- what the lobby shows ----

        [Test]
        public void ADeckThatCannotBePlayedIsADisabledRowWithItsReasonAndNothingHappensWhenItIsTapped()
        {
            using (var r = new Room(false, prepare: x => x.Own("Aaa draft", 12)))
            {
                string before = r.Mine.deckName;
                r.Click("DeckButton");
                const int draft = 0;   // (by name, the draft comes first)
                Assert.AreEqual(ButtonStyle.Disabled, r.StyleOf("PickRow_" + draft));
                StringAssert.Contains("minimum is 40", r.Text("PickRowNote_" + draft).text);
                Assert.AreEqual(Ui.Theme.danger, r.Text("PickRowNote_" + draft).color);
                r.Click("PickRow_" + draft);
                Assert.AreEqual(before, r.Mine.deckName);
                Assert.IsTrue(r.Has("PickList"), "the list stays open");
            }
        }

        [Test]
        public void BackClosesTheListAndTheLobbyIsThereAgain()
        {
            using (var r = new Room(true))
            {
                r.Click("DeckButton");
                r.Click("PickListBack");
                Assert.IsFalse(r.Has("PickList"));
                Assert.IsTrue(r.Has("Seat0") && r.Has("DeckButton"));
            }
        }

        [Test]
        public void TheReasonTheHostRefusedMyDeckShowsInTheStatusLineInDangerColour()
        {
            using (var r = new Room(false))
            {
                r.Session.Request("deck", "garbage");   // (the host checks its own request the same way as a client's)
                StringAssert.Contains("damaged", r.Text("Status").text);
                Assert.AreEqual(Ui.Theme.danger, r.Text("Status").color);
                r.Session.Request("ready", "1");
                Assert.AreEqual("", r.Text("Status").text, "the next thing that happens clears an old refusal");
            }
        }

        [Test]
        public void StartNeedsEveryChairToHaveAPlayableDeck()
        {
            using (var r = new Room(false))
            {
                for (int i = 0; i < 4; i++) r.Session.Lobby.seats[i].ready = true;
                r.Session.Request("ready", "1");
                Assert.AreEqual(ButtonStyle.Primary, r.StyleOf("StartButton"));
                r.Session.Lobby.seats[2].deckOk = false;
                r.Session.Request("ready", "1");
                Assert.AreEqual(ButtonStyle.Disabled, r.StyleOf("StartButton"));
            }
        }

        // ---- the first deck ----

        [Test]
        public void ADeckPickedBeforeTheRoomOpenedIsKept()
        {
            using (var r = new Room(false, prepare: x =>
            {
                var own = x.Own("Mine", 45);
                x.Session.Request("deck", DeckWire.Encode(own.name, own.main, own.extra));
            }))
                Assert.AreEqual("Mine", r.Mine.deckName);
        }

        // ---- shapes ----

        private static readonly string[] MayRunOver = { "Info", "Seat", "DeckButton", "Status", "PickRowNote_", "PickRowName_", "PickListTitle" };

        private static List<string> Wrapping(Room r)
        {
            var found = new List<string>();
            foreach (var text in r.Lobby.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (string.IsNullOrEmpty(text.text) || text.overflowMode == TextOverflowModes.Ellipsis || text.enableAutoSizing || MayRunOver.Any(n => text.name.StartsWith(n))) continue;
                float need = text.GetPreferredValues(text.text, 100000, 0).x, have = text.rectTransform.rect.width;
                if (need > have + 0.5f) found.Add($"{text.name} '{text.text}' needs {need:0} of {have:0}");
            }
            return found;
        }

        [TestCaseSource(typeof(ScreenCoverageTests), nameof(ScreenCoverageTests.StartCases))]
        public void NoLabelOfTheLobbyOrItsDeckListWrapsAndLongDeckNamesEndInAnEllipsis(int w, int h, bool notch, bool compact)
        {
            using (var r = new Room(compact, w, h, notch, x =>
            {
                var wide = x.Own(new string('W', 40), 45);
                x.Session.Request("deck", DeckWire.Encode(wide.name, wide.main, wide.extra));
            }))
            {
                var found = Wrapping(r);
                for (int i = 0; i < 4; i++)
                {
                    var text = r.Button("Seat" + i).GetComponentInChildren<TextMeshProUGUI>();
                    Assert.AreEqual(TextOverflowModes.Ellipsis, text.overflowMode, "Seat" + i);
                    Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, "Seat" + i);
                }
                Assert.AreEqual(TextOverflowModes.Ellipsis, r.Button("DeckButton").GetComponentInChildren<TextMeshProUGUI>().overflowMode);
                r.Click("DeckButton");
                found.AddRange(Wrapping(r));
                Assert.IsEmpty(found, string.Join(" | ", found));
            }
        }

        [Test]
        public void TheLobbyWrapTestGoesRedWhenTheButtonsAreCutNarrow()
        {
            using (var r = new Room(false))
            {
                foreach (var button in r.Lobby.GetComponentsInChildren<Button>(false).Where(b => b.name == "ReadyButton" || b.name == "LeaveButton"))
                    ((RectTransform)button.transform).sizeDelta = new Vector2(8, 40);
                Assert.IsNotEmpty(Wrapping(r), "the measurement sees a label that does not fit its box");
            }
        }

        [TestCaseSource(typeof(ScreenCoverageTests), nameof(ScreenCoverageTests.StartCases))]
        public void TheMessagesAboutAnotherVersionOrCardSetFitOneLineOfTheMenuStatusInEveryShape(int w, int h, bool notch, bool compact)
        {
            using (var s = new ScreenCoverageTests.Screens(w, h, notch, compact))
            {
                var view = new LanLobbyView(s.Screen, _ => { });
                var status = s.Named("Status").GetComponent<TextMeshProUGUI>();
                var messages = new[]
                {
                    LanHandshake.Check(LanHandshake.Version + 1, "a", "a"), LanHandshake.Check(LanHandshake.Version, "a", "b"),
                    LanHandshake.OldClientRefusal, LanHandshake.OldHostMessage, LanHandshake.Check(LanHandshake.Version - 1, "a", "a"),
                };
                foreach (string message in messages)
                {
                    view.ShowStatus(message);
                    float need = status.GetPreferredValues(message, 100000, 0).x;
                    Assert.LessOrEqual(need, status.rectTransform.rect.width, $"'{message}' on one line at {w}x{h} compact={compact}");
                }
            }
        }

        // ---- garbage ----

        private static Action UpdateOf(NetSession session) =>
            (Action)Delegate.CreateDelegate(typeof(Action), session, typeof(NetSession).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance));

        [Test]
        public void AnIdleFrameOfAHostWithAConnectedPlayerMakesNoGarbage()
        {
            var session = NetSession.Create("garbage-host");
            try
            {
                Assert.IsTrue(session.Host(32000 + new System.Random().Next(0, 900), "Host"));
                var update = UpdateOf(session);
                using (var raw = new TcpClient("127.0.0.1", session.Port))
                {
                    var stream = raw.GetStream();
                    var hello = System.Text.Encoding.UTF8.GetBytes(LanHandshake.HelloType + "|" + LanHandshake.Hello("garbage-dev", "Ana", CatalogFingerprint.Current, BuildIdentity.Current) + "\n");
                    stream.Write(hello, 0, hello.Length);
                    for (int i = 0; i < 200 && session.Lobby.Count < 2; i++) { System.Threading.Thread.Sleep(5); update(); }
                    Assert.AreEqual(2, session.Lobby.Count, "the player is in");
                    for (int i = 0; i < 50; i++) update();
                    long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) update(); });
                    Assert.AreEqual(0, made, "bytes made by 1000 idle frames of the host");
                }
            }
            finally { session.Close(); }
        }

        [Test]
        public void TheGarbageTestOfTheHostCanFailWhenAListIsMadeEveryFrame()
        {
            long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) { var lines = new List<string>(); lines.Add("x"); } });
            Assert.Greater(made, 10000);
        }

        // ---- unparked (Part 3) ----
        [TestCase(false)]
        [TestCase(true)]
        public void EachChairShowsItsPlayersDeckAndMyDeckButtonShowsMine(bool compact)
        {
            using (var r = new Room(compact))
            {
                var decks = r.Account.Decks;
                StringAssert.Contains("Ground", r.LabelOf("Seat0"), "the host's chair offers the first deck that can be played, by name");
                for (int i = 1; i < 4; i++) StringAssert.Contains(decks[i % decks.Count].name, r.LabelOf("Seat" + i), "the three starter decks go round the chairs");
                Assert.AreEqual("My deck: Ground", r.LabelOf("DeckButton"));
            }
        }
        [Test]
        public void PickingADeckGivesMyChairThatDeckAndCancelsReady()
        {
            SavedDeck mine = null;
            using (var r = new Room(false, prepare: x => mine = x.Own("Mine", 45)))
            {
                r.Session.Request("ready", "1");
                Assert.IsTrue(r.Mine.ready);
                r.Click("DeckButton");
                r.Click("PickRow_1");   // (by name: Ground, Mine, Sky, Tide)
                var picked = r.Session.Lobby.seats[0];
                Assert.AreEqual("Mine", picked.deckName);
                CollectionAssert.AreEqual(mine.main, picked.deck.Main);
                Assert.IsFalse(picked.ready, "a changed deck has to be agreed again");
                Assert.IsFalse(r.Has("PickList"), "the list closes");
                Assert.IsTrue(r.Has("Seat0"));
                Assert.AreEqual("My deck: Mine", r.LabelOf("DeckButton"));
            }
        }
        [Test]
        public void TheDeckButtonOpensTheListOfMyOwnDecks()
        {
            using (var r = new Room(false, prepare: x => x.Own("Mine", 45)))
            {
                r.Click("DeckButton");
                Assert.IsTrue(r.Has("PickList"));
                for (int i = 0; i < 4; i++) Assert.IsTrue(r.Has("PickRow_" + i), "row " + i);
                Assert.IsFalse(r.Has("PickRow_4"), "the three starter decks in the deck folder and the one saved here, nothing else");
                Assert.IsFalse(r.Has("Seat0"), "the lobby's own controls are out of the way while the list is open");
                Assert.AreEqual(ButtonStyle.Secondary, r.StyleOf("PickRow_0"), "the deck I play now is outlined");
            }
        }
        [Test]
        public void TheFirstDeckThatCanBePlayedIsOfferedWhenTheLobbyOpensAndNothingIsRemembered()
        {
            using (var r = new Room(false, prepare: x => x.Own("Aaa draft", 12)))
            {
                Assert.AreEqual("Ground", r.Mine.deckName, "the draft sorts first but cannot be played, so the next deck is taken");
                Assert.AreEqual("", r.Text("Status").text);
                Assert.IsFalse(PlayerPrefs.HasKey("DuelChaos.DeckLan"), "no deck is remembered between runs");
            }
        }

    }
}
