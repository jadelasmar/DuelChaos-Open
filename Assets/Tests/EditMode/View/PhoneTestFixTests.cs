using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Jad's phone test of 2026-11-17: one DEV button, Field slots that are not phone buttons, short pile chips with a tap area, Settings and the Play page over the
    // whole width, a Back button in the room, the join port in plain sight. (The text that ran out of its box: TextFitTests.)
    public class PhoneTestFixTests
    {
        private const float MinTap = 48;
        private static readonly (int w, int h)[] WidthShapes = { (1280, 720), (1920, 1080), (2400, 1080), (1024, 768) };

        private static void Settle(RectTransform root)
        {
            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true)) Tween.CompleteAll(rect);
            foreach (var group in root.GetComponentsInChildren<CanvasGroup>(true)) Tween.CompleteAll(group);
            Canvas.ForceUpdateCanvases();
        }

        private static List<Card> Deck()
        {
            var deck = new List<Card>();
            while (deck.Count < DuelEngine.MinDeckSize) deck.Add(new Card("Filler " + deck.Count));
            return deck;
        }

        private static BoardView Board(ScreenCoverageTests.Screens s, bool tag)
        {
            var decks = tag ? new[] { new[] { Deck(), Deck() }, new[] { Deck(), Deck() } } : new[] { new[] { Deck() }, new[] { Deck() } };
            var engine = new DuelEngine(decks, 8000);
            engine.Start();
            var metrics = s.Rig.Metrics;
            var board = new BoardView(s.Screen, s.Prefab, HudView.LeftWidth, HudView.BoardWidthFor(metrics.SafeWidth), metrics.SafeHeight);
            if (tag) board.SetLayout(BoardLayout.TwoVsTwo(board.Width, board.Height));
            board.Refresh(engine, engine.ActiveSeat, _ => CardState.Normal);
            return board;
        }

        private static Vector2 TapSize(Graphic graphic)
        {
            var rect = graphic.rectTransform.rect;
            var p = graphic.raycastPadding;
            return new Vector2(rect.width - p.x - p.z, rect.height - p.y - p.w);
        }

        public static IEnumerable<TestCaseData> BoardCases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool tag in new[] { false, true })
                    yield return new TestCaseData(shape.w, shape.h, tag).SetName($"{shape.name}_{(tag ? "TwoVsTwo" : "OneVsOne")}");
        }

        // ---- 1. the dev buttons ----

        [Test]
        public void TheDevToolsAreOneButtonThatOpensAListOfFourEntries()
        {
            using (var s = new ScreenCoverageTests.Screens(2400, 1080, false, true))
            {
                var debug = s.Screen.gameObject.AddComponent<DebugPanel>();
                debug.Build(s.Screen, s.Rig.Hud.DevStrip, null);
                var strip = s.Rig.Hud.DevStrip.GetComponentsInChildren<Button>(true);
                Assert.AreEqual(new[] { "DevToggle" }, strip.Select(b => b.name).ToArray(), "one button in the life plate");
                Assert.GreaterOrEqual(TapSize(strip[0].targetGraphic).y, MinTap, "a tap target on touch");
                var list = s.Named("LeftPanel").parent.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "DevList");
                Assert.IsFalse(list.gameObject.activeSelf, "closed at first");
                strip[0].onClick.Invoke();
                Assert.IsTrue(list.gameObject.activeSelf, "DEV opens the list");
                var rows = list.GetComponentsInChildren<Button>(false);
                CollectionAssert.AreEqual(new[] { "STYLE", "DEBUG", "CLEAR", "DRAW 5" }, rows.Select(b => b.GetComponentInChildren<TextMeshProUGUI>().text).ToArray());
                foreach (var row in rows) Assert.GreaterOrEqual(((RectTransform)row.transform).rect.height, MinTap, row.name);
                var safe = s.Rig.Root.rect;
                var box = s.Rig.InRoot(list);
                Assert.IsTrue(box.xMin >= safe.xMin - 0.5f && box.xMax <= safe.xMax + 0.5f && box.yMin >= safe.yMin - 0.5f && box.yMax <= safe.yMax + 0.5f, $"the list {box} is on the screen {safe}");
                rows[0].onClick.Invoke();
                Assert.IsFalse(list.gameObject.activeSelf, "an entry closes the list");
            }
        }

        // ---- 2. the Field slots, 3. the pile chips ----

        [TestCaseSource(nameof(BoardCases))]
        public void AFieldSlotIsACardShapedSlotThatSaysFsAndTakesATap(int w, int h, bool tag)
        {
            using (var s = new ScreenCoverageTests.Screens(w, h, false, true))
            {
                var board = Board(s, tag);
                var slots = s.Screen.GetComponentsInChildren<RectTransform>(false).Where(r => r.name.StartsWith("Slot_") && r.name.Contains("Field")).ToList();
                Assert.AreEqual(tag ? 4 : 2, slots.Count, "one Field slot for each player");
                foreach (var slot in slots)
                {
                    Assert.Less(slot.rect.width, slot.rect.height * 0.8f, "upright like a card, not a square like a phase button");
                    Assert.AreEqual(board.Layout.FieldSize.y, slot.rect.height, 0.01f, "the height the pile column gives it");
                    Assert.AreEqual("FZ", slot.Find("Caption").GetComponent<TextMeshProUGUI>().text);
                    Assert.IsNull(slot.GetComponent<Button>(), "not a button");
                    Assert.IsNotNull(slot.GetComponent<Clickable>(), "a tap shows the card");
                    var tap = TapSize(slot.GetComponent<Image>());
                    Assert.GreaterOrEqual(tap.x, MinTap, "tap width");
                    Assert.GreaterOrEqual(tap.y, MinTap - 4, "tap height (the FZ slot only shows a card and is the last slot to give room: the five slots of a 2v2 phone column leave it 46; the chips, which are buttons, keep 48)");
                }
                // (the colours are set per frame, BoardView.Tick: a Field slot is drawn as a zone that "holds" something, so its team's outline shows at rest)
                Assert.Greater(BoardView.ZoneEdgeColour(true, false, false, true, 0).a, 0.5f, "the outline of a Field slot shows at rest");
                Assert.AreNotEqual(BoardView.ZoneEdgeColour(true, false, false, true, 0), BoardView.ZoneEdgeColour(false, false, false, true, 0), "your colour and the foe's");
            }
        }

        [TestCaseSource(nameof(BoardCases))]
        public void APileChipIsAShortTwoLineBoxWithATapAreaOfTheMinimum(int w, int h, bool tag)
        {
            using (var s = new ScreenCoverageTests.Screens(w, h, false, true))
            {
                var board = Board(s, tag);
                var chips = s.Screen.GetComponentsInChildren<RectTransform>(false)
                    .Where(r => r.name.StartsWith("Slot_") && (r.name.Contains("Deck") || r.name.Contains("Fusion") || r.name.Contains("Grave") || r.name.Contains("Banished"))).ToList();
                Assert.AreEqual(tag ? 16 : 8, chips.Count, "four chips for each player");
                var taps = new List<Rect>();
                foreach (var chip in chips)
                {
                    Assert.Less(chip.rect.height, MinTap, chip.name + " is drawn smaller than a tap target");
                    var count = chip.Find("Count").GetComponent<TextMeshProUGUI>();
                    StringAssert.IsMatch("^(DK|EX|GY|BN)\\n\\d+$", count.text);   // two short lines: the word over the number
                    var graphic = chip.GetComponent<Image>();
                    Assert.GreaterOrEqual(TapSize(graphic).y, MinTap, chip.name + " tap height");
                    Assert.GreaterOrEqual(TapSize(graphic).x, MinTap, chip.name + " tap width");
                    var box = s.Rig.InRoot(chip);
                    var p = graphic.raycastPadding;
                    taps.Add(Rect.MinMaxRect(box.xMin + p.x, box.yMin + p.y, box.xMax - p.z, box.yMax - p.w));
                }
                for (int i = 0; i < taps.Count; i++)
                    for (int j = i + 1; j < taps.Count; j++)
                        Assert.IsFalse(Shrunk(taps[i]).Overlaps(Shrunk(taps[j])), $"the tap areas of {chips[i].name} and {chips[j].name} overlap");
                Assert.AreEqual(board.Layout.PileSlotSize.y, chips[0].rect.height, 0.01f);
                Assert.AreEqual(board.Layout.PileSlotSize.x, chips[0].rect.width, 0.01f, "every slot of the column is as wide as the FZ slot");
            }
        }

        private static Rect Shrunk(Rect r) => Rect.MinMaxRect(r.xMin + 0.5f, r.yMin + 0.5f, r.xMax - 0.5f, r.yMax - 0.5f);

        // ---- 5. Settings and the Play page take the whole width ----

        public static IEnumerable<TestCaseData> WidthCases() => WidthShapes.Select(shape => new TestCaseData(shape.w, shape.h).SetName($"{shape.w}x{shape.h}"));

        [TestCaseSource(nameof(WidthCases))]
        public void TheSettingsRowsRunFromTheRailToTheSameMarginOnTheRight(int w, int h)
        {
            using (new SettingsGuard())
            using (var s = new ScreenCoverageTests.Screens(w, h, false, true))
            {
                var screen = new SettingsScreen(s.Screen, 9, () => { });
                Settle(s.Screen);
                var safe = s.Rig.Root.rect;
                var tuning = LayoutTuning.Current.settings;
                for (int i = 0; i < SettingsScreen.Categories.Length; i++)
                {
                    screen.Select(i);
                    var rail = s.Rig.InRoot(screen.Rail(i));
                    float left = rail.xMin - safe.xMin, scale = screen.Page(i).lossyScale.x / s.Rig.Root.lossyScale.x;
                    Assert.AreEqual(tuning.railWidth * scale, rail.width, 0.01f, "the rail is as wide as the page scale makes it");
                    var rows = screen.Page(i).GetComponentsInChildren<Button>(false).Select(b => s.Rig.InRoot((RectTransform)b.transform)).ToList();
                    foreach (var row in rows)
                    {
                        Assert.AreEqual(left, safe.xMax - row.xMax, 0.51f, $"{SettingsScreen.Categories[i]}: the margin right of a row is the margin left of the rail");
                        Assert.AreEqual(rail.xMax + tuning.railGap * scale, row.xMin, 0.51f, "a row starts at the rail");
                        Assert.AreEqual(tuning.rowHeight * scale, row.height, 0.01f, "a row has its height times the page scale");
                    }
                }
            }
        }

        [TestCaseSource(nameof(WidthCases))]
        public void TheHostAndJoinCardsShareTheWholeWidth(int w, int h)
        {
            using (var s = new ScreenCoverageTests.Screens(w, h, false, true))
            {
                try
                {
                    new LanLobbyView(s.Screen, _ => { });
                    Settle(s.Screen);
                    var safe = s.Rig.Root.rect;
                    float pad = MenuLayout.Current.Padding;
                    var host = s.Rig.InRoot(s.Named("HostCard"));
                    var join = s.Rig.InRoot(s.Named("JoinCard"));
                    Assert.AreEqual(pad, host.xMin - safe.xMin, 0.51f, "the HOST card starts at the margin");
                    Assert.AreEqual(pad, safe.xMax - join.xMax, 0.51f, "the JOIN card ends at the same margin");
                    Assert.AreEqual(host.width, join.width, 0.51f, "the two cards are as wide as each other");
                    Assert.AreEqual(MenuLayout.Current.Gap * (s.Named("Content").lossyScale.x / s.Rig.Root.lossyScale.x), join.xMin - host.xMax, 0.51f, "side by side, one gap apart");
                    var back = s.Rig.InRoot((RectTransform)s.Screen.GetComponentsInChildren<Button>(false).First(b => b.name == "BackButton").transform);
                    Assert.AreEqual(host.xMin, back.xMin, 0.51f, "Back stands over the left edge of the cards");
                }
                finally { LanDiscovery.StopListener(); }
            }
        }

        // ---- 6. Back in the room ----

        private static Button BackOf(ScreenCoverageTests.Screens s) =>
            s.Named("LanLobby").GetComponentsInChildren<Button>(false).First(b => b.name == "BackButton");

        [Test]
        public void TheRoomHasABackButtonAtTheTopLeftThatLeavesForThePlayPage()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var room = ScreenCoverageTests.LanRoom(s);
                room.Session.ReloadOnLeave = false;
                Settle(s.Screen);
                var back = s.Rig.InRoot((RectTransform)BackOf(s).transform);
                var safe = s.Rig.Root.rect;
                float pad = MenuLayout.Current.Padding;
                Assert.AreEqual(pad, back.xMin - safe.xMin, 0.51f, "at the left margin");
                Assert.AreEqual(pad, safe.yMax - back.yMax, 0.51f, "at the top margin");
                Assert.IsFalse(back.Overlaps(s.Rig.InRoot((RectTransform)s.Named("LanLobby").Find("Panel"))), "clear of the room's panel");
                Assert.IsNotNull(s.Named("LanLobby").GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == "LeaveButton"), "Leave is still there");

                string ended = null;
                room.Session.Ended += message => ended = message ?? "";
                BackOf(s).onClick.Invoke();
                Assert.AreEqual("", ended, "the session ended, with no question");
                Assert.IsNull(NetSession.Current, "no session is left");
                Assert.AreEqual(StartScreen.LanMenu, StartScreens.TakeResume(), "the reload opens the Play page");
            }
        }

        [Test]
        public void EscapeAndTheAndroidBackKeyLeaveTheRoomToo()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var room = ScreenCoverageTests.LanRoom(s);
                room.Session.ReloadOnLeave = false;
                var keys = s.Named("LanLobby").GetComponent<StartScreenKeys>();
                Assert.IsNotNull(keys, "the room reads the Escape key (Android Back is Escape to the input system), on touch too");
                keys.Pressed(StartKey.Confirm);
                Assert.IsNotNull(NetSession.Current, "only Back leaves");
                keys.Pressed(StartKey.Back);
                Assert.IsNull(NetSession.Current);
                Assert.AreEqual(StartScreen.LanMenu, StartScreens.TakeResume());
            }
        }

        [Test]
        public void BackClosesTheDeckListBeforeItLeavesTheRoom()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var room = ScreenCoverageTests.LanRoom(s);
                room.Session.ReloadOnLeave = false;
                room.Click("DeckButton");
                LanLobbyView.Current.BackToPlayPage();
                Assert.IsNotNull(NetSession.Current, "the first Back closed the list");
                Assert.IsTrue(s.Named("LanLobby").Find("Panel").gameObject.activeSelf, "the room shows again");
                LanLobbyView.Current.BackToPlayPage();
                Assert.IsNull(NetSession.Current);
                StartScreens.TakeResume();
            }
        }

        [Test]
        public void BackAsksOnceWhileADuelOfTheRoomRuns()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var room = ScreenCoverageTests.LanRoom(s);
                room.Session.ReloadOnLeave = false;
                typeof(NetSession).GetProperty(nameof(NetSession.Started)).SetValue(room.Session, true);
                BackOf(s).onClick.Invoke();
                Assert.IsNotNull(NetSession.Current, "the first press does not leave a running duel");
                Assert.AreEqual(LanLobbyView.LeaveRunningDuel, s.Named("LanLobby").GetComponentsInChildren<TextMeshProUGUI>(false).First(t => t.name == "Status").text);
                BackOf(s).onClick.Invoke();
                Assert.IsNull(NetSession.Current, "the second press leaves");
                StartScreens.TakeResume();
            }
        }

        // ---- 7. the join port ----

        [Test]
        public void TheJoinCardShowsThePortBesideTheAddressWithoutOpeningAdvanced()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                try
                {
                    new LanLobbyView(s.Screen, _ => { });
                    Settle(s.Screen);
                    var fields = s.Screen.GetComponentsInChildren<TMP_InputField>(false).ToDictionary(f => f.name, f => f);
                    Assert.IsTrue(fields.ContainsKey("JoinPortInput"), "the port of a join is in plain sight");
                    Assert.IsFalse(fields.ContainsKey("PortInput"), "the port to host on stays under Advanced");
                    Assert.AreEqual(PlayerPrefs.GetInt("DuelChaos.LanJoinPort", NetSession.DefaultPort).ToString(), fields["JoinPortInput"].text, "the usual port until another is typed");
                    var ip = s.Rig.InRoot((RectTransform)fields["IpInput"].transform);
                    var port = s.Rig.InRoot((RectTransform)fields["JoinPortInput"].transform);
                    var join = s.Rig.InRoot(s.Named("JoinCard"));
                    Assert.AreEqual(ip.yMin, port.yMin, 0.01f, "on the row of the address");
                    Assert.Greater(port.xMin, ip.xMax, "right of the address");
                    Assert.LessOrEqual(port.xMax, join.xMax, "inside the JOIN card");
                    Assert.IsNotNull(s.Screen.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.name == "L_Port" && t.text == "Port"), "it is labelled");
                }
                finally { LanDiscovery.StopListener(); }
            }
        }

        [Test]
        public void AHostThatIsNotOnTheUsualPortSaysSoInTheRoom()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var room = ScreenCoverageTests.LanRoom(s);   // (hosts on a port over 33000)
                string info = s.Named("LanLobby").GetComponentsInChildren<TextMeshProUGUI>(false).First(t => t.name == "Info").text;
                StringAssert.Contains($"Listening on port {room.Session.Port}", info);
                StringAssert.Contains($"joiners must type {room.Session.Port} in the Port field", info);
                foreach (string ip in LanDiscovery.LocalIps().Take(4)) StringAssert.Contains(ip, info, "every address it listens on");
            }
        }
    }
}
