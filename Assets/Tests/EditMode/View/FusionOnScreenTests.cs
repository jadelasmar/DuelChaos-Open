using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // What a player sees and does to make a Fusion Summon, with the sample cards of the data (Merge S08; Merged Knight F01 from Earth Warrior 3 N04 and
    // Fire Pyro 3 N05; Merged Drake F02): the card menu, the questions (drawer, bar), the hover text of the EXTRA tile, and the Fusion tab of the pile browser at
    // every screen shape.
    public class FusionOnScreenTests
    {
        private static Card Real(string code) => CardFactory.FromCode(code);

        private static List<Card> Filler(params Card[] special)
        {
            var deck = new List<Card>(special);
            while (deck.Count < DuelEngine.MinDeckSize) deck.Add(new Card("Filler " + deck.Count));
            return deck;
        }

        // Seat 1 owns the Fusion Deck; the first turn, Main Phase 1. The cards of the table are placed later (Place), so they are not part of the 40.
        private static DuelEngine Duel(Card[] table, params Card[] fusions)
        {
            Assert.IsNotNull(table);
            var decks = new[] { new[] { Filler() }, new[] { Filler() } };
            var extra = new[] { new[] { fusions.ToList() }, new[] { new List<Card>() } };
            var engine = new DuelEngine(decks, 8000, 0, 0, DuelEngine.MinDeckSize, false, extra);
            engine.Start();
            return engine;
        }

        private static void Place(DuelEngine engine, Card card, Zone zone, bool faceUp = true)
        {
            engine.DebugPlace(card, engine.Teams[0].Seats[0], zone, faceUp ? Position.FaceUpAttack : Position.FaceDownDefense);
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // ---------- The card menu ----------

        private static CardActions Actions(DuelEngine engine) => new CardActions(() => engine, _ => { }, () => { }, run => run(engine));   // (a button runs its engine call, as DuelController.Send does)

        [Test]
        public void MergeAndOtherSpellsOfTheHand_HaveNoFusionSummonButton()
        {
            var merge = Real("S08");
            var engine = Duel(new[] { merge }, Real("F01"));
            Place(engine, merge, Zone.Hand);

            CollectionAssert.DoesNotContain(Actions(engine).For(merge).Select(a => a.Label), "Fusion Summon");
            CollectionAssert.Contains(Actions(engine).For(merge).Select(a => a.Label), "Activate");
        }

        // ---------- The questions: the Fusion Monsters in the drawer, the materials in the bar ----------

        [Test]
        public void AMergeFusionSummon_AsAPlayerAnswersIt_ShowsTheDrawerThenTheBarThenThePosition_AtBothSizes([Values(false, true)] bool compact)
        {
            Card merge = Real("S08"), w1 = Real("N04"), w2 = Real("N05");
            var knight = Real("F01");
            var engine = Duel(new[] { merge, w1, w2 }, knight);
            Place(engine, merge, Zone.Hand);
            Place(engine, w1, Zone.Hand);
            Place(engine, w2, Zone.MonsterZone);
            Assert.IsNull(engine.CheckActivate(merge));

            using (var screens = new ScreenCoverageTests.Screens(1920, 1080, false, compact))
            {
                var prompts = screens.Prompts();
                engine.Activate(merge);
                while (engine.PendingPrompt != null && engine.PendingPrompt.Type != PromptType.ChooseCards) engine.Pass();

                // 1. the Fusion Monster: it lives in the Fusion Deck, so the drawer shows it face-up
                prompts.Show(engine.PendingPrompt, engine, false, _ => true);
                Complete(screens);
                Assert.IsTrue(screens.Named("PromptDrawer").gameObject.activeInHierarchy, "the Fusion Deck is a pile: the drawer");
                Assert.AreEqual(1, screens.Named("PromptDrawer").GetComponentsInChildren<CardView>(false).Length, "Merged Knight is the one choice");
                CollectionAssert.Contains(screens.Named("PromptDrawer").GetComponentsInChildren<TMPro.TextMeshProUGUI>(false).Select(t => t.text), "Your Fusion Deck", "the group heading names the pile");
                Choose(engine, knight);

                // 2. the materials: on the board (hand and field), so the bar
                prompts.Show(engine.PendingPrompt, engine, false, _ => true);
                Complete(screens);
                Assert.IsTrue(screens.Named("PromptBar").gameObject.activeInHierarchy, "the materials lie on the board: the bar");
                Assert.IsFalse(screens.Rig.Root.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == "PromptDrawer"), "the drawer is gone");
                Choose(engine, w1);
                prompts.Show(engine.PendingPrompt, engine, false, _ => true);
                Choose(engine, w2);

                // 3. the position
                prompts.Show(engine.PendingPrompt, engine, false, _ => true);
                Complete(screens);
                Assert.IsTrue(screens.Named("PromptDialog").gameObject.activeInHierarchy, "Attack or Defense: the dialog");
                engine.AnswerOption(0);
                while (engine.PendingPrompt != null) engine.Pass();
            }

            Assert.AreEqual(Zone.MonsterZone, knight.Zone);
            Assert.AreEqual(Zone.Graveyard, w1.Zone);
            Assert.AreEqual(Zone.Graveyard, w2.Zone);
            Assert.AreEqual(Zone.Graveyard, merge.Zone);
        }

        private static void Complete(ScreenCoverageTests.Screens screens)
        {
            foreach (var rect in screens.Rig.Root.GetComponentsInChildren<RectTransform>(true)) Tween.CompleteAll(rect);
            foreach (var group in screens.Rig.Root.GetComponentsInChildren<CanvasGroup>(true)) Tween.CompleteAll(group);
        }

        // ---------- The EXTRA tile ----------

        private static HoverInfo Hover(DuelEngine engine, Seat viewer)
        {
            var theme = UnityEditor.AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            return new HoverInfo(theme, () => viewer, () => engine, _ => true, _ => null);
        }

        [Test]
        public void HoveringTheExtraTile_SaysHowManyCardsItHolds_AndInvitesOnlyTheOwnerToOpenIt()
        {
            var engine = Duel(new Card[0], Real("F01"), Real("F02"));
            var mine = engine.Teams[0].Seats[0];
            var foe = engine.Teams[1].Seats[0];

            var own = Hover(engine, mine).OfZone(ZoneKind.Fusion, mine, 0).info;
            StringAssert.Contains("Fusion Deck", own.Name);
            StringAssert.Contains("2 cards", own.Description);
            StringAssert.Contains("Tap", own.Description);
            Assert.IsTrue(own.Back, "the cards are secret: a card back");

            var seenByFoe = Hover(engine, foe).OfZone(ZoneKind.Fusion, mine, 0).info;
            StringAssert.Contains("2 cards", seenByFoe.Description);
            StringAssert.DoesNotContain("Tap", seenByFoe.Description, "the opponent only sees the count");
            Assert.IsTrue(seenByFoe.Back);

            var empty = Hover(engine, foe).OfZone(ZoneKind.Fusion, foe, 0).info;
            StringAssert.Contains("Empty", empty.Name, "no Fusion Deck: the empty tile");
        }

        // ---------- The Fusion tab of the pile browser ----------

        private static readonly (string name, int w, int h)[] Shapes = BoardLayoutFitTests.Shapes;

        public static IEnumerable<TestCaseData> ShapeCases()
        {
            foreach (var shape in Shapes)
                foreach (bool notch in new[] { false, true })
                    foreach (bool compact in new[] { false, true })
                        yield return new TestCaseData(shape.w, shape.h, notch, compact).SetName($"{shape.name}_{(notch ? "Notch" : "NoNotch")}_{(compact ? "Compact" : "Desktop")}");
        }

        private static PileView Browser(ScreenCoverageTests.Screens s, bool own)
        {
            var pile = new PileView(s.Screen, s.Prefab, HudView.LeftWidth, HudView.BoardWidthFor(s.Rig.Metrics.SafeWidth));
            var fusions = new List<Card> { Real("F01"), Real("F02"), Real("F01") };
            var yard = new List<Card> { new Card("A"), new Card("B") };
            pile.ShowTabs("Your", yard, new List<Card>(), PileTab.Fusion, null, own ? fusions : null);
            return pile;
        }

        [Test]
        public void TheFusionTab_ShowsTheFusionDeckFaceUp_AndOnlyForTheOwner()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                Browser(s, own: true);
                Complete(s);
                Assert.IsTrue(s.Named("PileTab_Fusion").gameObject.activeInHierarchy);
                Assert.AreEqual(3, s.Named("PileContent").childCount, "one cell for each Fusion Monster");
                StringAssert.Contains("Fusion Deck (3)", s.Named("PileTitle").GetComponent<TMPro.TextMeshProUGUI>().text);
            }
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var pile = new PileView(s.Screen, s.Prefab, HudView.LeftWidth, HudView.BoardWidthFor(s.Rig.Metrics.SafeWidth));
                pile.ShowTabs("Opponent's", new List<Card>(), new List<Card>(), PileTab.Graveyard);
                Complete(s);
                Assert.IsFalse(s.Screen.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == "PileTab_Fusion"), "the opponent's Fusion Deck has no tab");
                Assert.IsTrue(s.Named("PileTab_Graveyard").gameObject.activeInHierarchy);
            }
        }

        [Test]
        public void TheTabsSwitchBetweenTheThreePiles()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;   // (the browser Destroys the old cells: Unity logs that outside Play mode)
            try
            {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                Browser(s, own: true);
                s.Named("PileTab_Graveyard").GetComponent<Button>().onClick.Invoke();
                StringAssert.Contains("Graveyard (2)", s.Named("PileTitle").GetComponent<TMPro.TextMeshProUGUI>().text);
                s.Named("PileTab_Banished").GetComponent<Button>().onClick.Invoke();
                StringAssert.Contains("Banished cards (0)", s.Named("PileTitle").GetComponent<TMPro.TextMeshProUGUI>().text);
                s.Named("PileTab_Fusion").GetComponent<Button>().onClick.Invoke();
                StringAssert.Contains("Fusion Deck (3)", s.Named("PileTitle").GetComponent<TMPro.TextMeshProUGUI>().text);
            }
            }
            finally { UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false; }
        }

        // The panel lies inside the safe area; on a phone the tabs and Close take a tap of at least 64 units with at least 6 between them.
        [TestCaseSource(nameof(ShapeCases))]
        public void TheBrowserFitsTheScreen_AndItsTabsAreEasyToTap(int w, int h, bool notch, bool compact)
        {
            using (var s = new ScreenCoverageTests.Screens(w, h, notch, compact))
            {
                Browser(s, own: true);
                Complete(s);
                var safe = s.Rig.Root.rect;
                var panel = s.Rig.InRoot(s.Named("PilePanel"));
                Assert.IsTrue(panel.xMin >= safe.xMin - 0.5f && panel.xMax <= safe.xMax + 0.5f && panel.yMin >= safe.yMin - 0.5f && panel.yMax <= safe.yMax + 0.5f,
                    $"panel {panel} outside the safe area {safe}");

                var buttons = new[] { "PileTab_Graveyard", "PileTab_Banished", "PileTab_Fusion", "PileClose" }.Select(n => s.Named(n).GetComponent<Button>()).ToList();
                var taps = new List<Rect>();
                foreach (var button in buttons)
                {
                    var rect = s.Rig.InRoot((RectTransform)button.transform);
                    var pad = button.targetGraphic.raycastPadding;   // negative values grow the target
                    var tap = Rect.MinMaxRect(rect.xMin + pad.x, rect.yMin + pad.y, rect.xMax - pad.z, rect.yMax - pad.w);
                    taps.Add(tap);
                    Assert.GreaterOrEqual(tap.width, 64 - 0.5f, button.name + " is wide enough to tap");
                    Assert.IsTrue(rect.xMin >= panel.xMin && rect.xMax <= panel.xMax, button.name + " lies inside the panel");
                    if (compact) Assert.GreaterOrEqual(tap.height, 64 - 0.5f, button.name + " takes a tap in a 64-unit column on a phone");
                }
                var ordered = taps.OrderBy(t => t.xMin).ToList();
                for (int i = 1; i < ordered.Count; i++)
                    Assert.GreaterOrEqual(ordered[i].xMin - ordered[i - 1].xMax, 6 - 0.01f, "the gap between two tap targets");
                var title = s.Rig.InRoot(s.Named("PileTitle").GetComponent<RectTransform>());
                Assert.LessOrEqual(title.xMax, ordered[0].xMin + 0.01f, "the title does not run under the tabs");
            }
        }
    }
}
