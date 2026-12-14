using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using PrimeTween;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The slim prompt bar and the pick drawer must never lie over a HUD chip (life plates, turn banner, gear, phase buttons) or a tap target of the board (zones, pile chips,
    // Field slot), in any screen shape, on a desktop and on a phone. (Stop 4: on a phone the bar covered the "YOU" life plate.)
    // Coordinates are the board's (origin top-left of the board area, y down), as in HudBoardOverlapTests.
    public class PromptBarOverlapTests
    {
        public enum Kind { BoardPick, ResponseWindow, HandPick, PilePick, LookDialog }

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool notch in new[] { false, true })
                    foreach (bool compact in new[] { false, true })
                        foreach (Kind kind in new[] { Kind.BoardPick, Kind.ResponseWindow, Kind.HandPick, Kind.PilePick, Kind.LookDialog })
                            yield return new TestCaseData(shape.w, shape.h, notch, compact, kind)
                                .SetName($"{kind}_{shape.name}_{(notch ? "Notch" : "NoNotch")}_{(compact ? "Compact" : "Desktop")}");
        }

        private static void Overlaps(List<string> problems, string label, Rect bar, IEnumerable<(string label, Rect rect)> others)
        {
            foreach (var (name, rect) in others)
            {
                float across = Mathf.Min(bar.xMax, rect.xMax) - Mathf.Max(bar.xMin, rect.xMin);
                float down = Mathf.Min(bar.yMax, rect.yMax) - Mathf.Max(bar.yMin, rect.yMin);
                if (across > 0.5f && down > 0.5f) problems.Add($"{label} {bar} covers {name} {rect} by {across:0} x {down:0}");
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void TheBarCoversNoHudChipAndNoTapTarget(int w, int h, bool notch, bool compact, object kind)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, notch, compact))
            {
                var root = screens.Screen;
                var hud = HudBoardOverlapTests.HudRects(root);   // before the prompt adds its own layers
                Assert.GreaterOrEqual(hud.Count, 8, "the test must see the phase buttons, the gear button and the LP chips");
                float boardWidth = HudView.BoardWidthFor(screens.Rig.Metrics.SafeWidth);
                var layout = BoardLayout.OneVsOne(boardWidth, screens.Rig.Metrics.SafeHeight);

                var seat = screens.Engine.ActiveSeat;
                var cards = (Kind)kind == Kind.PilePick ? seat.Deck.Take(4).ToList() : seat.Hand.Take(2).ToList();   // (a card of the Deck: the drawer)
                if ((Kind)kind == Kind.BoardPick || (Kind)kind == Kind.ResponseWindow)
                    foreach (var card in cards) typeof(Card).GetProperty("Zone").SetValue(card, Zone.MonsterZone);   // a card on the board: the bar, not the drawer
                var prompt = (Kind)kind == Kind.LookDialog ? Prompt.Look(seat, "A random card of your opponent's hand. Look at it, then press OK.", cards[0])
                                                            : Prompt.ChooseCards(seat, "Choose 1 monster", cards, 1, 1);
                prompt.IsResponse = (Kind)kind == Kind.ResponseWindow;
                var prompts = screens.Prompts();
                prompts.CentreLine = () => layout.CentreY;
                prompts.Show(prompt, screens.Engine, false, _ => true);
                var bar = screens.Named((Kind)kind == Kind.PilePick ? "PromptDrawer" : (Kind)kind == Kind.LookDialog ? "PromptDialog" : "PromptBar");
                Tween.CompleteAll(bar);

                var rect = screens.Rig.InRoot(bar);
                var asBoard = Rect.MinMaxRect(rect.xMin - root.rect.xMin - HudView.LeftWidth, root.rect.yMax - rect.yMax,
                                              rect.xMax - root.rect.xMin - HudView.LeftWidth, root.rect.yMax - rect.yMin);
                Assert.Greater(rect.width, 100, "the test must measure the real bar or drawer");
                var problems = new List<string>();
                Overlaps(problems, bar.name, asBoard, hud);
                // A discard from your hand puts the bar on the centre line (it must not cover the hand), where it lies over the monster rows by design:
                // the pile chips and the Field slot are still checked there, except the two Banished chips: the pile column spans both rows, so its BN chip lies
                // at the centre line, and the bar covers its count for the duration of a discard (Jad decides, 2026-11-17).
                // The drawer covers the lower third of the board by design (the board stays visible above it): only the HUD is checked against it.
                bool zonesCounted = (Kind)kind == Kind.BoardPick || (Kind)kind == Kind.ResponseWindow;
                if ((Kind)kind != Kind.PilePick && (Kind)kind != Kind.LookDialog)   // (the look dialog lies in the middle of the board by design: only the HUD is checked)
                    Overlaps(problems, "PromptBar", asBoard, HudBoardOverlapTests.BoardRects(layout)
                    .Where(r => !r.label.Contains("Hand") && !((Kind)kind == Kind.HandPick && r.label.Contains("Banished"))
                                && (zonesCounted || !(r.label.Contains("Monster") || r.label.Contains("SpellTrap")))));
                Assert.IsEmpty(problems, string.Join("\n", problems));
            }
        }

        // On a phone the buttons of the bar take a tap of at least 64 units, with at least 6 units between two of them.
        [Test]
        public void TheBarButtonsAreEasyToTapOnAPhone([Values(Kind.BoardPick, Kind.ResponseWindow)] Kind kind)
        {
            using (var screens = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var seat = screens.Engine.ActiveSeat;
                var cards = seat.Hand.Take(2).ToList();
                foreach (var card in cards) typeof(Card).GetProperty("Zone").SetValue(card, Zone.MonsterZone);
                var prompt = Prompt.ChooseCards(seat, "Choose 1 monster", cards, 1, 1);
                prompt.IsResponse = kind == Kind.ResponseWindow;
                prompt.CanCancel = true;
                screens.Prompts().Show(prompt, screens.Engine, false, _ => true);
                var bar = screens.Named("PromptBar");
                Tween.CompleteAll(bar);

                var taps = bar.GetComponentsInChildren<UnityEngine.UI.Button>(false).Select(b =>
                {
                    var rect = screens.Rig.InRoot((RectTransform)b.transform);
                    var pad = b.targetGraphic.raycastPadding;
                    return (name: b.name, tap: Rect.MinMaxRect(rect.xMin + pad.x, rect.yMin + pad.y, rect.xMax - pad.z, rect.yMax - pad.w));
                }).OrderBy(t => t.tap.xMin).ToList();
                Assert.GreaterOrEqual(taps.Count, 3, "Cancel, Confirm, Peek (and the two mute buttons of a response window)");
                foreach (var (name, tap) in taps) Assert.GreaterOrEqual(tap.height, 64 - 0.5f, name + " takes a tap in a 64-unit column");
                for (int i = 1; i < taps.Count; i++)
                    Assert.GreaterOrEqual(taps[i].tap.xMin - taps[i - 1].tap.xMax, 6 - 0.01f, $"{taps[i - 1].name} and {taps[i].name}");
            }
        }
    }
}
