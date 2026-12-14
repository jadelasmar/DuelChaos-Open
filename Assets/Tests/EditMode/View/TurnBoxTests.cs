using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The turn box (Jad, 2026-11-17): one line on a phone and a desktop alike: "TURN n · PHASE", with the player's name (else the deck's) between them
    // when it is not the viewer's turn. No seat codes, no "· YOU", no row of seat chips: the side is the colour (orange yours, teal theirs).
    public class TurnBoxTests
    {
        private static List<Card> Deck()
        {
            var deck = new List<Card>();
            while (deck.Count < DuelEngine.MinDeckSize) deck.Add(new Card("Filler " + deck.Count));
            return deck;
        }

        private static DuelEngine Engine(bool tag)
        {
            var decks = tag ? new[] { new[] { Deck(), Deck() }, new[] { Deck(), Deck() } } : new[] { new[] { Deck() }, new[] { Deck() } };
            var engine = new DuelEngine(decks, tag ? 16000 : 8000);
            engine.Start();
            return engine;
        }

        private static TextMeshProUGUI Line(HudRig rig, string name) =>
            rig.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "TurnBanner").GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == name);

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void TheBoxShowsTheTurnNumberWhoseTurnItIsAndThePhaseOnThreeLines(bool compact, bool tag)
        {
            using (var rig = new HudRig(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact))
            {
                var engine = Engine(tag);
                rig.Hud.TurnName = seat => "Rowan";
                var viewer = engine.ActiveSeat;
                rig.Hud.Refresh(engine, viewer, 8000, Phase.Main1, true);
                Assert.AreEqual("TURN 1 · MAIN PHASE 1", Line(rig, "Turn").text, "my own turn: no name");
                var other = engine.OpposingTeam(viewer.Team).Seats[0];
                rig.Hud.Refresh(engine, other, 8000, Phase.Main1, true);   // the screen faces the other seat: the active player is somebody else
                Assert.AreEqual("TURN 1 · Rowan · MAIN PHASE 1", Line(rig, "Turn").text, "their name between the turn and the phase");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoSeatCodeNoYouSuffixAndNoSeatChipsAreLeft(bool tag)
        {
            using (var rig = new HudRig(1280, 720, false, true))
            {
                var engine = Engine(tag);
                rig.Hud.Refresh(engine, engine.ActiveSeat, 8000, Phase.Main1, true);
                var banner = rig.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "TurnBanner");
                Assert.IsFalse(banner.GetComponentsInChildren<RectTransform>(true).Any(r => r.name.StartsWith("TurnChip")), "no seat chips");
                foreach (var text in banner.GetComponentsInChildren<TextMeshProUGUI>(true))
                    foreach (string banned in new[] { "1A", "2A", "1B", "2B", "YOU", "OPPONENT", "TEAMMATE" })
                        StringAssert.DoesNotContain(banned, text.text);
            }
        }

        [Test]
        public void TheColourSaysWhichSideIsOnTurn()
        {
            using (var rig = new HudRig(1280, 720, false, true))
            {
                var engine = Engine(true);
                var viewer = engine.ActiveSeat;
                rig.Hud.Refresh(engine, viewer, 16000, Phase.Main1, true);
                Assert.AreEqual(Ui.Theme.focus, Line(rig, "Turn").color, "my team: orange");
                var foe = engine.OpposingTeam(viewer.Team).Seats[0];
                rig.Hud.Refresh(engine, foe, 16000, Phase.Main1, true);
                Assert.AreEqual(Ui.Theme.foe, Line(rig, "Turn").color, "the screen faces the other team: the player on turn is a foe, teal");
            }
        }

        [Test]
        public void TheBoxIsThreeLinesThatFitItsBoxOnAPhoneAt18UnitsOrMore()
        {
            using (var rig = new HudRig(1280, 720, false, true))
            {
                var engine = Engine(true);
                rig.Hud.TurnName = seat => "A rather long player name here";
                var other = engine.OpposingTeam(engine.ActiveSeat.Team).Seats[0];
                rig.Hud.Refresh(engine, other, 16000, Phase.Battle, true);
                var banner = rig.InRoot(rig.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "TurnBanner"));
                var line = Line(rig, "Turn");
                var rect = rig.InRoot(line.rectTransform);
                Assert.GreaterOrEqual(rect.xMin, banner.xMin - 0.01f); Assert.LessOrEqual(rect.xMax, banner.xMax + 0.01f);
                Assert.GreaterOrEqual(rect.yMin, banner.yMin - 0.01f); Assert.LessOrEqual(rect.yMax, banner.yMax + 0.01f);
                var size = line.enableAutoSizing ? line.fontSizeMin : line.fontSize;
                Assert.GreaterOrEqual(size, 18f - 0.01f, line.name + " is 18 units or more");
            }
        }

        // ---- the names ----

        [Test]
        public void TheNameIsThePlayersThenTheDeckThenPlayerN()
        {
            var engine = Engine(false);
            var names = new SeatNames(() => false);
            var setup = new DuelSetup(new[] { new SeatDeck { Name = "Dragons", Player = "Jad" }, new SeatDeck { Name = "Zombies", Player = "" } });
            names.Assign(engine, setup, DuelMode.Normal);
            Assert.AreEqual("Jad", names.TurnName(engine.TurnOrder[0]), "the player's own name first");
            Assert.AreEqual("Zombies", names.TurnName(engine.TurnOrder[1]), "no name: the deck's");
            names.Assign(engine, null, DuelMode.Test);
            Assert.AreEqual("Player 2", names.TurnName(engine.TurnOrder[1]), "no setup at all: Player n");
            names.Assign(engine, new DuelSetup(new[] { new SeatDeck { Name = "", Player = "a<size=999>b" }, new SeatDeck() }), DuelMode.Normal);
            Assert.AreEqual("asize=999>b", names.TurnName(engine.TurnOrder[0]), "a '<' from another machine never starts a tag");
        }

        [Test]
        public void ATwoVsTwoGameNamesEachOfTheFourPlayers()
        {
            var engine = Engine(true);
            var names = new SeatNames(() => true);
            var seats = new[] { new SeatDeck { Name = "D1", Player = "Ann" }, new SeatDeck { Name = "D2", Player = "" }, new SeatDeck { Name = "D3", Player = "Cy" }, new SeatDeck { Name = "D4", Player = "" } };
            names.Assign(engine, new DuelSetup(seats), DuelMode.Tag);
            CollectionAssert.AreEqual(new[] { "Ann", "D2", "Cy", "D4" }, engine.TurnOrder.Select(names.TurnName).ToArray());
        }
    }
}
