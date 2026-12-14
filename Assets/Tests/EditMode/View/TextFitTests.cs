using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DuelChaos.Engine;
using NUnit.Framework;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // No text runs out of its box (Jad's phone test, 2026-11-17: "STY LE", "DEB UG", a type line cut to "[FIRE · Pyro / Eff...", a zone tag over the panel edge).
    // Every TMP text of every screen, on the five shapes of the matrix and the two portrait phones, must fit the rectangle it was given:
    //   - a one-line text is not wider than its box, a wrapping text is not taller than it, and no single word is wider than the box (that is what breaks
    //     "STYLE" into "STY / LE");
    //   - or it is on the Intentional list below: a text that ends in an ellipsis on purpose, or one that scrolls. Anything else that uses an ellipsis or sits
    //     in a scroll view fails until it is listed, so a new cut-off text is a decision and not an accident.
    // The text of a card is part of its picture and is not checked. Touch only: OneLayoutTests proves a mouse has the same rects.
    public class TextFitTests
    {
        // "Parent/Name" (a * stands for anything) -> why the text may be longer than its box.
        internal static readonly (string pattern, string why)[] Intentional =
        {
            ("TurnBanner/Who", "a long player name shrinks, then ends in an ellipsis"),
            ("LogViewport/Lines", "the log scrolls"),
            ("DescriptionView/Description", "the effect text of the card viewer scrolls"),
            ("TextContent/CardText", "the effect text of the deck builder's preview scrolls"),
            ("Cell*/Name", "a card name under a pool cell is one line; the preview shows it whole"),
            ("Row*/Name", "a card name in the deck list is one line; the preview shows it whole"),
            ("Seat*/Label", "a player or deck name in a chair is one line"),
            ("DeckButton/Label", "a long deck name on the My deck button"),
            ("PickRow_*/PickRow*", "a deck name or its note in the deck list is one line"),
            ("SeatDeck_*/Label", "a long deck name on a seat's deck button"),
            ("Content/SeatNote_*", "the note under a seat's deck is one line"),
        };

        private static readonly Regex Tags = new Regex("<[^>]+>");
        private static readonly char[] Spaces = { ' ', '\n', '\t', ' ' };

        private static readonly (string name, int w, int h)[] Shapes =
            BoardLayoutFitTests.Shapes.Concat(new[] { ("390x844", 390, 844), ("360x640", 360, 640) }).ToArray();

        private static string Key(TextMeshProUGUI text) => text.transform.parent.name + "/" + text.name;

        private static bool Listed(string key) =>
            Intentional.Any(entry => Regex.IsMatch(key, "^" + Regex.Escape(entry.pattern).Replace("\\*", ".*") + "$"));

        // null = the text fits (or is intentionally cut or scrolled), else what is wrong with it.
        internal static string Problem(TextMeshProUGUI text)
        {
            if (string.IsNullOrEmpty(text.text) || text.GetComponentInParent<CardView>(true) != null) return null;
            var field = text.GetComponentInParent<TMP_InputField>(true);
            if (field != null && field.textComponent == text) return null;   // what is typed scrolls inside its field
            var scroll = text.GetComponentInParent<ScrollRect>(true);
            // A row inside a scrolling page must fit its own box; only a text that IS the scrolled content (or lies straight in it) may be longer.
            if (scroll != null && scroll.content != text.rectTransform && scroll.content != text.transform.parent) scroll = null;
            bool ellipsis = text.overflowMode == TextOverflowModes.Ellipsis;
            string key = Key(text);
            if ((ellipsis || scroll != null) && Listed(key)) return null;
            string cut = ellipsis ? " (cut with an ellipsis: list it in Intentional if that is meant)" : scroll != null ? " (it scrolls: list it in Intentional)" : "";

            var rect = text.rectTransform.rect;
            bool auto = text.enableAutoSizing;
            float before = text.fontSize;
            if (auto) { text.enableAutoSizing = false; text.fontSize = text.fontSizeMin; }   // a text that shrinks is measured at its smallest size
            try
            {
                bool wraps = text.textWrappingMode != TextWrappingModes.NoWrap;
                var need = wraps ? text.GetPreferredValues(text.text, rect.width, 0) : text.GetPreferredValues(text.text);
                float slack = text.fontSize * 0.35f;   // the leading above and below a line: the glyphs themselves are inside a box of about 0.85 em
                bool tooWide = !wraps && need.x > rect.width + 0.5f && !(scroll != null && scroll.horizontal);
                bool tooTall = need.y > rect.height + slack && !(scroll != null && scroll.vertical);
                if (tooWide || tooTall) return $"{key} '{Shorten(text.text)}' needs {need.x:0} x {need.y:0}, has {rect.width:0} x {rect.height:0}{cut}";
                if (wraps)
                    foreach (string word in Tags.Replace(text.text, "").Split(Spaces, StringSplitOptions.RemoveEmptyEntries))
                        if (text.GetPreferredValues(word).x > rect.width + 0.5f) return $"{key}: the word '{word}' is wider than its box ({rect.width:0}) and breaks";
                return null;
            }
            finally
            {
                if (auto) { text.fontSize = before; text.enableAutoSizing = true; }
            }
        }

        internal static List<string> Problems(RectTransform root)
        {
            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true)) Tween.CompleteAll(rect);
            foreach (var group in root.GetComponentsInChildren<CanvasGroup>(true)) Tween.CompleteAll(group);
            Canvas.ForceUpdateCanvases();
            return root.GetComponentsInChildren<TextMeshProUGUI>(false).Select(Problem).Where(p => p != null).Distinct().ToList();
        }

        private static string Shorten(string text) => (text.Length > 28 ? text.Substring(0, 28) + "…" : text).Replace("\n", " / ");

        // ---- the menus, the prompts and every other screen of ScreenCoverageTests ----

        public static IEnumerable<TestCaseData> ScreenCases()
        {
            foreach (var (name, _) in ScreenCoverageTests.All)
                foreach (var shape in Shapes)
                    foreach (bool compact in new[] { true, false })
                        yield return new TestCaseData(name, shape.w, shape.h, compact).SetName($"{name}_{shape.name}_{(compact ? "Compact" : "Desktop")}").SetCategory("Fit_" + name);
        }

        [TestCaseSource(nameof(ScreenCases))]
        [Category("TextFit")]
        public void EveryTextOfTheScreenFitsItsBox(string screen, int w, int h, bool compact)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                ScreenCoverageTests.All.First(a => a.name == screen).open(screens);
                var problems = Problems(screens.Screen);
                Assert.IsEmpty(problems, $"{problems.Count} texts: " + string.Join(" | ", problems.Take(6)));
            }
        }

        // ---- the duel: the HUD after a Refresh, the board with its chips and Field slots, the dev buttons, the card viewer ----

        public static IEnumerable<TestCaseData> DuelCases()
        {
            foreach (var shape in Shapes)
                foreach (bool tag in new[] { false, true })
                    foreach (bool compact in new[] { true, false })
                        yield return new TestCaseData(shape.w, shape.h, tag, compact).SetName($"{(tag ? "TwoVsTwo" : "OneVsOne")}_{shape.name}_{(compact ? "Compact" : "Desktop")}");
        }

        private static List<Card> Deck()
        {
            var deck = new List<Card>();
            while (deck.Count < DuelEngine.MinDeckSize) deck.Add(new Card("Filler " + deck.Count));
            return deck;
        }

        internal static DuelEngine Engine(bool tag)
        {
            var decks = tag ? new[] { new[] { Deck(), Deck() }, new[] { Deck(), Deck() } } : new[] { new[] { Deck() }, new[] { Deck() } };
            var engine = new DuelEngine(decks, tag ? 16000 : 8000);
            engine.Start();
            return engine;
        }

        // The duel screen as a player sees it in a dev build: HUD, board and the dev buttons with the Card Lab's entries showing.
        internal static void BuildDuel(ScreenCoverageTests.Screens s, DuelEngine engine)
        {
            var metrics = s.Rig.Metrics;
            var board = new BoardView(s.Screen, s.Prefab, HudView.LeftWidth, HudView.BoardWidthFor(metrics.SafeWidth), metrics.SafeHeight);
            if (engine.IsTagDuel) board.SetLayout(BoardLayout.TwoVsTwo(board.Width, board.Height));
            board.Refresh(engine, engine.ActiveSeat, _ => CardState.Normal);
            board.Tick(0, false);   // (the zones take their colours in the frame update)
            s.Rig.Hud.Refresh(engine, engine.ActiveSeat, engine.IsTagDuel ? 16000 : 8000, Phase.Main1, true);
            var debug = s.Screen.gameObject.AddComponent<DebugPanel>();
            debug.Build(s.Screen, s.Rig.Hud.DevStrip, null);
            debug.Lab.Enter();
            debug.ToggleList();   // the DEV list open: STYLE, DEBUG, CLEAR, DRAW 5
        }

        [TestCaseSource(nameof(DuelCases))]
        [Category("TextFit")]
        public void EveryTextOfTheDuelScreenFitsItsBox(int w, int h, bool tag, bool compact)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                BuildDuel(screens, Engine(tag));
                var problems = Problems(screens.Screen);
                Assert.IsEmpty(problems, $"{problems.Count} texts: " + string.Join(" | ", problems.Take(6)));
            }
        }

        // "TEAM 1 · YOU" is the longest caption of your life plate: no dev button may lie over it.
        [TestCaseSource(nameof(DuelCases))]
        [Category("TextFit")]
        public void NoDevButtonCoversTheCaptionOfYourLifePlate(int w, int h, bool tag, bool compact)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                BuildDuel(screens, Engine(tag));
                var caption = screens.Screen.GetComponentsInChildren<TextMeshProUGUI>(false).First(t => t.name == "Label" && t.text.EndsWith("YOU"));
                var box = screens.Rig.InRoot(caption.rectTransform);
                var words = new Rect(box.x, box.y, caption.GetPreferredValues(caption.text).x, box.height);
                var over = screens.Rig.Hud.DevStrip.GetComponentsInChildren<Button>(false)
                    .Where(b => screens.Rig.InRoot((RectTransform)b.transform).Overlaps(words)).Select(b => b.name).ToList();
                Assert.IsEmpty(over, $"over '{caption.text}': " + string.Join(", ", over));
            }
        }

        // The card viewer with the longest type line of the card set, under every chip a zone, a hand or a pile can give it (2v2: the teammate's are the longest).
        [TestCaseSource(nameof(ViewerCases))]
        [Category("TextFit")]
        public void TheCardViewerFitsTheLongestTypeLineAndEveryZoneTag(int w, int h, bool compact)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                var engine = Engine(true);
                var viewer = engine.ActiveSeat;
                var hover = new HoverInfo(Ui.Theme, () => viewer, () => engine, _ => true, _ => null);
                var longest = CardFactory.BuiltCards().OrderByDescending(c => CardText.ViewerType(c).Length).First();
                var infos = new List<ViewerInfo> { hover.FoeHand(engine.Opponents(viewer)[0], 5), HoverInfo.CardInfo(longest, "TEAMMATE'S HAND", Ui.Theme.focus, null) };
                foreach (var seat in new[] { viewer, viewer.Teammate, engine.Opponents(viewer)[0] })
                    foreach (ZoneKind kind in Enum.GetValues(typeof(ZoneKind)))
                    {
                        var zone = hover.OfZone(kind, seat, 4).info;
                        infos.Add(zone);
                        infos.Add(HoverInfo.CardInfo(longest, zone.Chip, zone.ChipColour, null));   // the same tag over a real card
                    }

                var problems = new List<string>();
                var panel = screens.Rig.Hud.ViewerRoot;
                foreach (var info in infos)
                {
                    screens.Rig.Hud.ShowInViewer(info);
                    problems.AddRange(Problems(panel));
                    var chip = (RectTransform)panel.Find("Chip");
                    if (chip.rect.width > panel.rect.width - 2 * chip.anchoredPosition.x + 0.5f) problems.Add($"the tag '{info.Chip}' is {chip.rect.width:0} wide and leaves the panel");
                }
                problems = problems.Distinct().ToList();
                Assert.IsEmpty(problems, $"{problems.Count} texts: " + string.Join(" | ", problems.Take(6)));
            }
        }

        public static IEnumerable<TestCaseData> ViewerCases() =>
            Shapes.SelectMany(shape => new[] { true, false }.Select(compact => new TestCaseData(shape.w, shape.h, compact).SetName($"{shape.name}_{(compact ? "Compact" : "Desktop")}")));
    }
}
