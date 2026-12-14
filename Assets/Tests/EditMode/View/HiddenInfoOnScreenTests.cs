using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using PrimeTween;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using DuelChaos.Tests.Support;

namespace DuelChaos.View.Tests
{
    // What a player sees of hidden information that a card makes visible, on the test-only HiddenInfoCards: the hands that are shown, the look dialog, and the log lines.
    public class HiddenInfoOnScreenTests
    {

        private static List<Card> Filler(params Card[] special)
        {
            var deck = new List<Card>(special);
            while (deck.Count < DuelEngine.MinDeckSize) deck.Add(new Card("Filler " + deck.Count));
            return deck;
        }

        private static DuelEngine Duel(Card[] mine, Card[] foes)
        {
            var engine = new DuelEngine(new[] { new[] { Filler(mine) }, new[] { Filler(foes) } }, 8000, 0, 0, DuelEngine.MinDeckSize, false, null);
            engine.Start();
            return engine;
        }

        private static void Complete(Transform root)
        {
            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true)) Tween.CompleteAll(rect);
            foreach (var group in root.GetComponentsInChildren<CanvasGroup>(true)) Tween.CompleteAll(group);
        }

        // ---------- A shown hand is drawn face-up ----------

        private static List<CardView> FoeHandViews(Transform root) =>
            root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "FoeHand").SelectMany(t => t.GetComponentsInChildren<CardView>(true)).ToList();

        // The foe hand of a board drawn once (a redraw of a hand Destroys its old cards, which Unity refuses outside Play mode: every state gets a fresh board).
        private static List<(bool faceUp, Card card)> DrawnFoeHand(DuelEngine engine, Seat viewer, bool compact)
        {
            using (var screens = new ScreenCoverageTests.Screens(1920, 1080, false, compact))
            {
                float boardWidth = HudView.BoardWidthFor(screens.Rig.Metrics.SafeWidth);
                var board = new BoardView(screens.Screen, screens.Prefab, HudView.LeftWidth, boardWidth, screens.Rig.Metrics.SafeHeight);
                board.Refresh(engine, viewer, _ => CardState.Normal);
                Complete(screens.Screen);
                return FoeHandViews(screens.Screen).Select(v => (v.FaceUp, v.Card)).ToList();
            }
        }

        [Test]
        public void ATurnPlayerReveal_ShowsTheOpponentsHandFaceUp_OnlyInTheirTurn([Values(false, true)] bool compact)
        {
            var play = HiddenInfoCards.TurnPlayerReveal();
            var engine = Duel(new Card[0], new Card[0]);
            var me = engine.Teams[0].Seats[0];
            var foeHand = engine.Teams[1].Seats[0].Hand;
            engine.DebugPlace(play, me, Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.Activate(play);
            Assert.IsTrue(play.IsFaceUp);
            while (engine.PendingPrompt != null) engine.Pass();

            var mine = DrawnFoeHand(engine, me, compact);
            Assert.AreEqual(foeHand.Count, mine.Count, "one picture for each card of their hand");
            Assert.IsTrue(mine.All(v => !v.faceUp), "my turn: only MY hand is shown, theirs stays as backs");

            TestEndTurn(engine);
            var theirs = DrawnFoeHand(engine, me, compact);
            Assert.AreEqual(engine.Teams[1].Seats[0].Hand.Count, theirs.Count);
            Assert.IsTrue(theirs.All(v => v.faceUp), "their turn: their hand is shown to me, face-up");
            CollectionAssert.AreEquivalent(engine.Teams[1].Seats[0].Hand, theirs.Select(v => v.card), "the faces are the real cards of their hand");
        }

        private static void TestEndTurn(DuelEngine engine)
        {
            engine.EndTurn();
            while (engine.PendingPrompt != null && engine.PendingPrompt.Text.StartsWith("Hand limit"))
                engine.AnswerCards(Enumerable.Range(0, engine.PendingPrompt.Min).ToArray());
        }

        [Test]
        public void AOneWayReveal_ShowsTheOpponentsHandToMe_ThroughTheBoard()
        {
            var eye = HiddenInfoCards.OneWayReveal();
            var engine = Duel(new Card[0], new Card[0]);
            var me = engine.Teams[0].Seats[0];
            engine.DebugPlace(eye, me, Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.Activate(eye);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.IsTrue(DrawnFoeHand(engine, me, false).All(v => v.faceUp), "their hand, face-up, for me");
            Assert.IsFalse(engine.HandShownTo(me, engine.Teams[1].Seats[0]), "mine is not shown to them");
        }

        // ---------- The look dialog ----------

        [Test]
        public void AFaceDownLook_ShowsTheFaceDownCardFaceUp_ToTheLooker_AndOkClosesIt([Values(false, true)] bool compact)
        {
            var look = HiddenInfoCards.FaceDownLook();
            var secret = SampleCards.Make("S08");   // a Spell of the shipped set, Set by the opponent
            var engine = Duel(new Card[0], new Card[0]);
            var me = engine.Teams[0].Seats[0];
            engine.DebugPlace(secret, engine.Teams[1].Seats[0], Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(look, me, Zone.Hand);
            engine.Activate(look);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();
            Assert.AreEqual(PromptType.ChooseCards, engine.PendingPrompt.Type);
            engine.AnswerCards(new[] { 0 });
            Assert.IsTrue(engine.PendingPrompt.IsLook);

            using (var screens = new ScreenCoverageTests.Screens(1920, 1080, false, compact))
            {
                var prompts = new PromptView(screens.Screen, screens.Prefab, run => run(engine), HudView.LeftWidth, HudView.BoardWidthFor(screens.Rig.Metrics.SafeWidth));
                prompts.Show(engine.PendingPrompt, engine, false, card => !ReferenceEquals(card, secret));   // the board would hide it: the look still shows it
                Complete(screens.Screen);
                var shown = screens.Named("LookCard").GetComponentInChildren<CardView>();
                Assert.IsTrue(shown.FaceUp, "the looker sees the face");
                Assert.AreSame(secret, shown.Card);
                var ok = screens.Named("OKButton");
                var rect = screens.Rig.InRoot((RectTransform)ok.transform);
                Assert.GreaterOrEqual(rect.height, 64 - 0.5f, "OK is a 64-unit tap");

                ok.GetComponent<Button>().onClick.Invoke();
                Assert.IsNull(engine.PendingPrompt, "OK answers the look");
                Assert.IsFalse(secret.IsFaceUp, "the card stays face-down on the board");
            }
        }

        [Test]
        public void ALook_IsLoggedWithoutTheCard()
        {
            var look = HiddenInfoCards.HandLook();
            var engine = Duel(new Card[0], new Card[0]);
            engine.DebugPlace(look, engine.Teams[0].Seats[0], Zone.Hand);
            engine.Activate(look);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();
            var seen = engine.PendingPrompt.Cards[0];
            engine.AnswerOption(0);

            var message = engine.Log.OfType<CardLookedAtMessage>().Single();
            StringAssert.DoesNotContain(seen.Name, message.ToString());
        }
    }
}
