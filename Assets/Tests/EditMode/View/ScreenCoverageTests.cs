using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using PrimeTween;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Phase 2b part C: one test that opens EVERY screen of the game on a desktop and on a phone, for the five screen shapes of CLAUDE.md with and without a
    // notch, and checks two things of each:
    //   - its content fits the screen: the rectangle of its box lies inside the safe area;
    //   - no text of it is smaller on the screen than the minimum (16 units on a desktop, 18 on a phone). The size on the screen is the font size times
    //     the scale of the box it lives in: a menu laid out for 1920 x 1080 and shrunk to 2/3 for a phone shows its 18-unit text at 12.
    // It is written BEFORE the menus are fixed (Phase 2d, a native 1280 x 720 layout for the phone) and is meant to fail until then: its list of red cases
    // is the list of work. The in-duel panels (card viewer, HUD) have their own tests.
    public class ScreenCoverageTests
    {
        private class Host : MonoBehaviour { }

        internal sealed class Screens : IDisposable
        {
            public readonly HudRig Rig;
            public readonly CardView Prefab;
            public readonly DuelEngine Engine;
            private readonly GameObject host;
            private readonly StartScreen previousOpen = StartScreens.Open;
            private readonly float savedMusic = AudioLibrary.MusicVolume, savedEffects = AudioLibrary.EffectsVolume, savedUi = AudioLibrary.UiVolume;

            public Screens(int w, int h, bool notch, bool compact)
            {
                AudioLibrary.MusicVolume = AudioLibrary.EffectsVolume = AudioLibrary.UiVolume = 1f;   // the slider rects depend on the saved volumes
                Rig = new HudRig(w, h, notch, compact);
                SettingsScreen.RememberCategoryForTests(0);   // (the open category is static: a run cut short must not decide what a snapshot sees)
                Prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
                Assert.IsNotNull(Prefab, "Assets/Prefabs/Card.prefab (made by DuelChaos > Build Duel UI)");
                host = new GameObject("CoverageHost", typeof(Host));
                var decks = new[] { new[] { Deck() }, new[] { Deck() } };
                Engine = new DuelEngine(decks, 8000);
                Engine.Start();
            }

            private static List<Card> Deck()
            {
                var deck = new List<Card>();
                while (deck.Count < DuelEngine.MinDeckSize) deck.Add(new Card("Filler " + deck.Count));
                return deck;
            }

            public RectTransform Screen => Rig.Root;

            // A deck store in a temp folder (never the real persistentDataPath) with one valid deck and one draft, made on first use.
            private string deckFolder;
            private DeckStore deckStore;
            public DeckStore Decks
            {
                get
                {
                    if (deckStore != null) return deckStore;
                    deckFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "duelchaos-screens-" + Guid.NewGuid().ToString("N"));
                    deckStore = new DeckStore(deckFolder);
                    var jad = CardFactory.PlayableStarterDecks()[0];   // (a legal deck: Jad's list has 63 main cards until he trims it)
                    deckStore.Save(new SavedDeck { id = DeckStore.NewId(), name = "My Jad", main = new List<string>(jad.main) });
                    deckStore.Save(new SavedDeck { id = DeckStore.NewId(), name = "Half deck", main = jad.main.GetRange(0, 10) });
                    return deckStore;
                }
            }

            public PromptView Prompts() =>
                new PromptView(Screen, Prefab, _ => { }, HudView.LeftWidth, HudView.BoardWidthFor(Rig.Metrics.SafeWidth));

            public RectTransform Named(string name) =>
                Screen.GetComponentsInChildren<RectTransform>(false).First(r => r.name == name);

            // Things a screen needs that are not part of it (a LAN session): closed when the screens are.
            private readonly List<Action> cleanups = new List<Action>();
            public void OnDispose(Action cleanup) => cleanups.Add(cleanup);

            public void Dispose()
            {
                foreach (var cleanup in cleanups) cleanup();
                UnityEngine.Object.DestroyImmediate(host);
                Rig.Dispose();
                if (deckFolder != null && System.IO.Directory.Exists(deckFolder)) System.IO.Directory.Delete(deckFolder, true);
                StartScreens.Open = previousOpen;
                AudioLibrary.MusicVolume = savedMusic; AudioLibrary.EffectsVolume = savedEffects; AudioLibrary.UiVolume = savedUi;
            }
        }

        // A LAN lobby on a real host session (a free port) with four chairs, one of them with a deck of its own; closed with the screens.
        internal sealed class LanRoomHandle
        {
            public NetSession Session;
            public Screens Screens;
            public void Click(string name) => Screens.Screen.GetComponentsInChildren<UnityEngine.UI.Button>(false).First(b => b.name == name).onClick.Invoke();
        }

        internal static LanRoomHandle LanRoom(Screens s)
        {
            var session = NetSession.Create("coverage-host");
            Assert.IsTrue(session.Host(33000 + new System.Random().Next(0, 900), "Host"));
            var defaults = CardFactory.PlayableStarterDecks().Select(SeatDeck.From).ToArray();
            for (int i = 1; i < 4; i++) session.Lobby.Join(100 + i, "Player" + i, defaults, false, "dev" + i);
            s.OnDispose(session.Close);
            new LanLobbyView(s.Screen, _ => { }, session, s.Decks);
            return new LanRoomHandle { Session = session, Screens = s };
        }

        // name -> (opens it, names the boxes whose rectangle and text are checked)
        internal static readonly (string name, Func<Screens, RectTransform[]> open)[] All =
        {
            ("StartScreen", s => { new ModePicker(s.Screen, _ => { }); return new[] { s.Named("ModePicker") }; }),
            ("StartSettings", s => { var picker = new ModePicker(s.Screen, _ => { }); picker.OpenSettings(); foreach (var rect in s.Screen.GetComponentsInChildren<RectTransform>(true)) Tween.CompleteAll(rect); return new[] { s.Named("SettingsScreen") }; }),
            ("DeckBuilder", s => { new DeckBuilderView(s.Screen, _ => { }, s.Decks.LoadAll().First(d => d.name == "My Jad").id, s.Decks); return new[] { s.Named("DeckBuilder") }; }),
            ("DeckBuilderDeckMenu", s => { var view = new DeckBuilderView(s.Screen, _ => { }, s.Decks.LoadAll().First(d => d.name == "My Jad").id, s.Decks); view.OpenDeckMenu(); return new[] { s.Named("DeckBuilder") }; }),
            ("DeckBuilderDelete", s => { var view = new DeckBuilderView(s.Screen, _ => { }, s.Decks.LoadAll().First(d => d.name == "My Jad").id, s.Decks); view.AskDelete(); return new[] { s.Named("DeckBuilder") }; }),
            ("DeckBuilderDraft", s => { new DeckBuilderView(s.Screen, _ => { }, s.Decks.LoadAll().First(d => d.name == "Half deck").id, s.Decks); return new[] { s.Named("DeckBuilder") }; }),
            ("GearMenu", s => { s.Rig.Hud.ToggleMenu(); return new[] { s.Named("Menu") }; }),
            ("LanLobby", s => { new LanLobbyView(s.Screen, _ => { }); return new[] { s.Named("LanMenu") }; }),
            ("LanLobbyRoom", s => { LanRoom(s); return new[] { s.Named("LanLobby") }; }),
            ("LanLobbyDeckList", s => { LanRoom(s).Click("DeckButton"); return new[] { s.Named("LanLobby") }; }),
            ("LanLobbyRefused", s => { LanRoom(s).Session.Request("deck", "garbage"); return new[] { s.Named("LanLobby") }; }),
            ("LanVersionMismatch", s => { new LanLobbyView(s.Screen, _ => { }).ShowStatus(LanHandshake.Check(LanHandshake.Version, "a", "b")); return new[] { s.Named("LanMenu") }; }),
            ("LanJoinTimeout", s => { new LanLobbyView(s.Screen, _ => { }).ShowStatus(LanErrors.Failure(null, true, "192.168.100.100", 27786)); return new[] { s.Named("LanMenu") }; }),
            ("LanJoinWrongVersion", s => { new LanLobbyView(s.Screen, _ => { }).ShowStatus(LanErrors.Refused(LanHandshake.Check(2, "a", "b"), "192.168.100.100:27786")); return new[] { s.Named("LanMenu") }; }),
            ("OnlineMenu", s => { LanLobbyView.OnlineTabOpen = true; try { new LanLobbyView(s.Screen, _ => { }); } finally { LanLobbyView.OnlineTabOpen = false; } return new[] { s.Named("LanMenu") }; }),
            ("OnlineSettings", s => { LanLobbyView.OnlineTabOpen = true; try { new LanLobbyView(s.Screen, _ => { }); } finally { LanLobbyView.OnlineTabOpen = false; } s.Named("OnlineSettingsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); return new[] { s.Named("OnlineSettings") }; }),
            ("OnlineLobbyHost", s => { OnlineRooms.Host(s, 4, 2); return new[] { s.Named("LanLobby") }; }),
            ("OnlineLobbyHost1v1", s => { OnlineRooms.Host(s, 2, 1); return new[] { s.Named("LanLobby") }; }),
            ("OnlineLobbyJoiner", s => { OnlineRooms.Joiner(s, 4, 3); return new[] { s.Named("LanLobby") }; }),
            ("OnlineEnd", s => { new OnlineEndScreen(s.Screen, "The host left the game.", "Ask your friend to host again and join with the new code.", () => { }); return new[] { s.Named("OnlineEnd") }; }),
            ("PromptYesNo", s => { s.Prompts().Show(Prompt.YesNo(s.Engine.ActiveSeat, "Activate Dusk Beacon?"), s.Engine, false, _ => true); return new[] { s.Named("PromptDialog") }; }),
            ("PromptOptions", s => { s.Prompts().Show(Prompt.ChooseOption(s.Engine.ActiveSeat, "Choose one effect", "Draw 1 card", "Destroy 1 monster", "Gain 500 Life Points"), s.Engine, false, _ => true); return new[] { s.Named("PromptDialog") }; }),
            ("PromptPosition", s => { var card = s.Engine.ActiveSeat.Hand.First(); s.Prompts().Show(Prompt.ChoosePosition(s.Engine.ActiveSeat, "Choose a position", card), s.Engine, false, _ => true); return new[] { s.Named("PromptDialog") }; }),
            ("PromptLook", s => { var card = s.Engine.ActiveSeat.Hand.First(); s.Prompts().Show(Prompt.Look(s.Engine.ActiveSeat, "A random card of your opponent's hand. Look at it, then press OK.", card), s.Engine, false, _ => false); return new[] { s.Named("PromptDialog") }; }),
            ("PromptPickFromHand", s => { var cards = s.Engine.ActiveSeat.Hand.Take(5).ToList(); s.Prompts().Show(Prompt.ChooseCards(s.Engine.ActiveSeat, "Discard 1 card", cards, 1, 1), s.Engine, false, _ => true); return new[] { s.Named("PromptBar") }; }),
            ("PromptPickFromPile", s => { var cards = s.Engine.ActiveSeat.Deck.Take(6).ToList(); s.Prompts().Show(Prompt.ChooseCards(s.Engine.ActiveSeat, "Add 1 card to your hand", cards, 1, 1), s.Engine, false, _ => true); return new[] { s.Named("PromptDrawer") }; }),
            ("PileBrowser", s =>
            {
                var pile = new PileView(s.Screen, s.Prefab, HudView.LeftWidth, HudView.BoardWidthFor(s.Rig.Metrics.SafeWidth));
                var cards = Enumerable.Range(0, 14).Select(i => new Card("Pile card " + i)).ToList();
                pile.ShowTabs("YOUR", cards, cards.Take(3).ToList(), PileTab.Graveyard);
                return new[] { s.Named("PileOverlay") };
            }),
            ("ActionMenu", s =>
            {
                var anchor = Ui.Rect(s.Screen, "MenuAnchor").At(s.Screen.rect.width / 2 - 60, s.Screen.rect.height / 2 - 85, 120, 170);
                var menu = new ActionMenu(s.Screen, _ => { });
                menu.Show(anchor, new List<CardAction> { new CardAction("Summon", null, () => { }), new CardAction("Set", null, () => { }), new CardAction("Activate", "Not now.", () => { }) }, true);
                return new[] { s.Named("ActionMenu") };
            }),
            ("SurrenderDialog", s => { s.Rig.Hud.ShowSurrenderConfirm(true); return new[] { s.Named("SurrenderConfirm").Find("Dialog") as RectTransform }; }),
            ("EndScreen", s => { s.Prompts().ShowEnd("VICTORY", "Your opponent's Life Points reached 0."); return new[] { s.Named("EndScreen").Find("Centre") as RectTransform }; }),
        };

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var (name, _) in All)
                foreach (var shape in BoardLayoutFitTests.Shapes)
                    foreach (bool notch in new[] { false, true })
                        foreach (bool compact in new[] { true, false })
                        {
                            yield return new TestCaseData(name, shape.w, shape.h, notch, compact)
                                .SetName($"{name}_{shape.name}_{(notch ? "Notch" : "NoNotch")}_{(compact ? "Compact" : "Desktop")}").SetCategory("Cov_" + name);
                        }
        }

        [TestCaseSource(nameof(Cases))]
        [Category("ScreenCoverage")]
        public void EveryScreenFitsTheSafeAreaAndKeepsItsTextAtTheMinimumSize(string screen, int w, int h, bool notch, bool compact)
        {
            using (var screens = new Screens(w, h, notch, compact))
            {
                var open = All.First(a => a.name == screen).open;
                var boxes = open(screens);
                foreach (var box in boxes)
                {
                    if (box == null) continue;
                    Tween.CompleteAll(box);   // (a screen comes in with a short slide: it is measured where it comes to rest)
                    var group = box.GetComponent<CanvasGroup>();
                    if (group != null) Tween.CompleteAll(group);
                }
                var safe = screens.Rig.Root.rect;
                float minimum = compact ? UiTheme.MinTextSize : UiTheme.MinTextSize;
                float rootScale = screens.Rig.Root.lossyScale.x;
                var problems = new List<string>();
                foreach (var box in boxes)
                {
                    Assert.IsNotNull(box, "the screen's box");
                    var rect = screens.Rig.InRoot(box);
                    if (rect.xMin < safe.xMin - 0.5f || rect.xMax > safe.xMax + 0.5f || rect.yMin < safe.yMin - 0.5f || rect.yMax > safe.yMax + 0.5f)
                        problems.Add($"{box.name} {rect} is not inside the safe area {safe}");
                    foreach (var text in box.GetComponentsInChildren<TextMeshProUGUI>(false))
                    {
                        if (text.GetComponentInParent<CardView>(true) != null || string.IsNullOrEmpty(text.text)) continue;   // the text of a card is part of its picture
                        float size = (text.enableAutoSizing ? text.fontSizeMin : text.fontSize) * text.transform.lossyScale.x / rootScale;
                        if (size < minimum - 0.01f) problems.Add($"{text.name} '{Shorten(text.text)}' shows at {size:0.#} (minimum {minimum})");
                    }
                }
                // (a long list of the same small text says one thing: show the first few)
                if (problems.Count > 0) Assert.Fail($"{problems.Count} problems: " + string.Join(" | ", problems.Take(3)));
            }
        }

        public static IEnumerable<TestCaseData> StartCases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool notch in new[] { false, true })
                    foreach (bool compact in new[] { true, false })
                        yield return new TestCaseData(shape.w, shape.h, notch, compact)
                            .SetName($"StartRows_{shape.name}_{(notch ? "Notch" : "NoNotch")}_{(compact ? "Compact" : "Desktop")}");
        }

        // The start screen's own parts (the screen root is the whole safe area, so the test above cannot catch one of them leaving it).
        [TestCaseSource(nameof(StartCases))]
        [Category("ScreenCoverage")]
        public void TheMainMenuShowsEveryEntryInsideTheSafeArea(int w, int h, bool notch, bool compact)
        {
            using (var screens = new Screens(w, h, notch, compact))
            {
                new ModePicker(screens.Screen, _ => { }, null, screens.Decks);
                var box = screens.Named("ModePicker");
                Tween.CompleteAll(box);
                var group = box.GetComponent<CanvasGroup>();
                if (group != null) Tween.CompleteAll(group);
                var safe = screens.Rig.Root.rect;
                var parts = box.GetComponentsInChildren<RectTransform>(false).Where(r => r.name.StartsWith("Row_") || r.name == "StartButton" || r.name == "Duel" || r.name == "Chaos" || r.name == "Mark").ToList();
                Assert.AreEqual(StartRows.For(true, StartRows.CanQuit).Count, parts.Count(r => r.name.StartsWith("Row_")), "one row for each choice (the Editor is a dev build)");
                var outside = parts.Select(r => (r.name, rect: screens.Rig.InRoot(r)))
                                   .Where(p => p.rect.xMin < safe.xMin - 0.5f || p.rect.xMax > safe.xMax + 0.5f || p.rect.yMin < safe.yMin - 0.5f || p.rect.yMax > safe.yMax + 0.5f)
                                   .Select(p => $"{p.name} {p.rect} outside {safe}").ToList();
                Assert.IsEmpty(outside, string.Join(" | ", outside));
            }
        }

        private static string Shorten(string text) => text.Length > 24 ? text.Substring(0, 24) + "…" : text.Replace("\n", " ");
    }
}
