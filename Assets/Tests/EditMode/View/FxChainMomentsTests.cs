using System;
using System.Collections;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Phase 1c: the end states of chains and spells, beams and the reactions of targets, control change and Decks. Each movement is
    // jumped to its end (Complete(), or FinishAll() for the ones that belong to a coroutine), so these tests do not wait.
    public class FxChainMomentsTests
    {
        private class Host : MonoBehaviour { }
        private class Counter { public int Hits; }

        private GameObject root;
        private FxView fx;
        private SpellTrapFx spell;
        private UiTheme previousTheme;
        private bool previousCompact, previousPause;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            previousCompact = HudView.Compact;
            previousPause = SpellTrapFx.PauseInBackground;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
            Assert.IsNotNull(Ui.Theme, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
            Assert.IsNotNull(prefab, "Assets/Prefabs/Card.prefab (made by DuelChaos > Build Duel UI)");
            ResponseSettings.ResetForTests();
            HudView.Compact = false;
            SpellTrapFx.PauseInBackground = false;
            CardView.IdleMotion = true;
            root = new GameObject("FxChainRoot", typeof(RectTransform), typeof(Host));
            fx = new FxView((RectTransform)root.transform, prefab, root.GetComponent<Host>()) { ShakeRoot = (RectTransform)root.transform };
            spell = new SpellTrapFx(fx, _ => null, _ => null, _ => null, () => null, () => null);
        }

        [TearDown]
        public void TearDown()
        {
            fx.FinishAll();
            UnityEngine.Object.DestroyImmediate(root);
            Ui.Theme = previousTheme;
            HudView.Compact = previousCompact;
            SpellTrapFx.PauseInBackground = previousPause;
            ResponseSettings.ResetForTests();
        }

        // Plays a coroutine of SpellTrapFx to its end without a frame loop: every PrimeTween tween it waits for is jumped to its end.
        private void Play(IEnumerator run)
        {
            while (run.MoveNext())
            {
                if (run.Current is IEnumerator inner && inner.GetType().Namespace != "PrimeTween") Play(inner);   // a coroutine of ours that it waits for
                fx.FinishAll();
            }
        }

        private static int ActiveChildren(Transform parent)
        {
            int count = 0;
            for (int i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i).gameObject.activeSelf) count++;
            return count;
        }

        private CardView Ghost(Vector2 at, float scale = 1, float angle = 0) => fx.Ghost(new Card("Test Monster"), true, at, scale, angle);

        // ---- beam, charge, reaction ----

        [Test]
        public void ABeamUsesItsPiecesAndGivesThemBack()
        {
            var beam = fx.BeamTween(Vector2.zero, new Vector2(300, 100), Color.cyan, 0.35f);
            Assert.IsTrue(beam.isAlive, "a beam is playing");
            Assert.AreEqual(3, fx.ActivePieces, "the glow of the line, its bright core and the head");
            int made = fx.Particles.childCount;
            fx.FinishAll();
            Assert.AreEqual(0, fx.ActivePieces);
            fx.BeamTween(Vector2.zero, new Vector2(300, 100), Color.cyan, 0.35f);
            Assert.AreEqual(made, fx.Particles.childCount, "the second beam made no new objects");
        }

        [Test]
        public void TheChargeOfAnEquipCardIsFinishedAndPooled()
        {
            fx.Charge(Vector2.zero, Color.cyan, 120, 0.4f, 16);
            Assert.AreEqual(16, fx.ActivePieces);
            fx.FinishAll();
            Assert.AreEqual(0, fx.ActivePieces, "the motes went back to the pool when the effect was finished");
        }

        [TestCase(AffectKind.Stopped)]
        [TestCase(AffectKind.Negated)]
        [TestCase(AffectKind.Boosted)]
        [TestCase(AffectKind.Weakened)]
        [TestCase(AffectKind.Redirected)]
        [TestCase(AffectKind.PositionForced)]
        [TestCase(AffectKind.Equipped)]
        public void ATargetReactsAndEndsWhereItStood(AffectKind kind)
        {
            var at = new Vector2(20, 30);
            var ghost = Ghost(at, 0.6f, 10);
            var rt = (RectTransform)ghost.transform;
            var reaction = fx.React(ghost, kind, 0.85f);
            Assert.IsTrue(reaction.isAlive, "a reaction is playing");
            reaction.progress = 0.7f;
            bool moved = rt.anchoredPosition != at || !Mathf.Approximately(rt.localScale.x, 0.6f) || !Mathf.Approximately(rt.localEulerAngles.z, 10f);
            Assert.IsTrue(moved, kind + " shows something at 70 %");
            reaction.Complete();
            Assert.AreEqual(at, rt.anchoredPosition);
            Assert.AreEqual(0.6f, rt.localScale.x, 1e-4f);
            Assert.AreEqual(10f, rt.localEulerAngles.z, 1e-2f);
        }

        [Test]
        public void ANegateStampsACrossAndGivesItsPiecesBack()
        {
            var stamp = fx.Cross(Vector2.zero, 200, Color.magenta, 0.4f);
            Assert.IsTrue(stamp.isAlive);
            Assert.AreEqual(1, fx.ActiveCrosses);
            Assert.AreEqual(2, fx.ActivePieces, "the two bars of the cross");
            stamp.Complete();
            Assert.AreEqual(0, fx.ActiveCrosses);
            Assert.AreEqual(0, fx.ActivePieces);
        }

        // ---- control change, Deck ----

        [Test]
        public void ATakeoverLandsOnTheNewZoneOnceAndStaysThere()
        {
            var ghost = Ghost(new Vector2(-300, 100), 0.5f, 0);
            var counter = new Counter();
            var flight = fx.Takeover(ghost, new Vector2(250, -120), 0.7f, 180, counter, static c => c.Hits++);
            Assert.IsTrue(flight.isAlive);
            flight.Complete();
            var rt = (RectTransform)ghost.transform;
            Assert.AreEqual(1, counter.Hits);
            Assert.AreEqual(250f, rt.anchoredPosition.x, 1e-3f);
            Assert.AreEqual(-120f, rt.anchoredPosition.y, 1e-3f);
            Assert.AreEqual(0.7f, rt.localScale.x, 1e-4f);
            Assert.AreEqual(180f, rt.localEulerAngles.z, 1e-2f);
            Assert.IsTrue(ghost.gameObject.activeSelf, "the copy stays until the board is drawn again");
        }

        [Test]
        public void TheRiffleOfADeckUsesSixCardsAndGivesThemAllBack()
        {
            var back = Ui.Theme.BackFor(0);
            var riffle = fx.Riffle(Vector2.zero, back, 0.4f, 0, 0.8f);
            Assert.IsTrue(riffle.isAlive);
            Assert.AreEqual(6, ActiveChildren(fx.Root), "six card backs");
            riffle.Complete();
            Assert.AreEqual(0, ActiveChildren(fx.Root));
            var again = fx.Riffle(Vector2.zero, back, 0.4f, 0, 0.8f);
            Assert.AreEqual(6, fx.Root.childCount, "the second shuffle made no new objects");
            again.Complete();
        }

        // ---- chains and spells (SpellTrapFx) ----

        [Test]
        public void TickAllocatesNothing()
        {
            var cards = new[] { new Card("A"), new Card("B"), new Card("C") };
            for (int i = 0; i < cards.Length; i++)
                Play(spell.Activate(cards[i], Ghost(new Vector2(i * 150, 0)), new Vector2(i * 150, 0), 1, Color.cyan, i + 1, null, ActivationStyle.Spell));
            for (int i = 0; i < 20; i++) spell.Tick(0.016f);   // warm up (the first frames may make the lists)
            GC.Collect();
            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            for (int i = 0; i < 3000; i++) spell.Tick(0.016f);
            long grown = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before;
            Assert.Less(grown, 8192, "bytes the heap grew by in 3000 frames of a chain of three cards");
            Assert.AreEqual(3, spell.Charging);
        }

        [Test]
        public void ASpellActivationEndsReadyAndItsCollapseGivesTheMotesBack()
        {
            var card = new Card("Test Spell");
            Play(spell.Activate(card, Ghost(Vector2.zero), Vector2.zero, 1, Color.cyan, 1, null, ActivationStyle.Spell));
            Assert.AreEqual(1, spell.Charging, "the card charges after its activation");
            Assert.AreEqual(14, fx.ActivePieces, "the motes of its aura");
            Play(spell.Collapse(card));
            Assert.AreEqual(0, spell.Charging);
            Assert.AreEqual(0, fx.ActivePieces, "the charge collapsed into the card");
        }

        [Test]
        public void ASetTrapThatSnapsFaceUpShakesTheScreenAndASpellDoesNot()
        {
            var run = spell.Activate(new Card("Spell"), Ghost(Vector2.zero), Vector2.zero, 1, Color.cyan, 1, null, ActivationStyle.Spell);
            run.MoveNext();
            Assert.IsFalse(fx.Shaking, "a spell is activated without a shake");
            fx.FinishAll();
            var ambush = spell.Activate(new Card("Trap"), Ghost(new Vector2(200, 0)), new Vector2(200, 0), 1, Color.magenta, 1, null, ActivationStyle.Ambush);
            ambush.MoveNext();
            Assert.IsTrue(fx.Shaking, "a Set trap that flips to chain strikes with a shake");
        }

        [Test]
        public void ReducedEffectsGiveTheAmbushNoShake()
        {
            ResponseSettings.ReduceFx = true;
            var ambush = spell.Activate(new Card("Trap"), Ghost(Vector2.zero), Vector2.zero, 1, Color.magenta, 1, null, ActivationStyle.Ambush);
            ambush.MoveNext();
            Assert.IsFalse(fx.Shaking);
        }

        [Test]
        public void ANegateStampsACrossOnTheCardAndEndsSettled()
        {
            var card = new Card("Test Spell");
            Play(spell.Activate(card, Ghost(Vector2.zero), Vector2.zero, 1, Color.cyan, 1, null, ActivationStyle.Spell));
            var negate = spell.Negate(card, false);
            negate.MoveNext();
            Assert.AreEqual(1, fx.ActiveCrosses, "a cross is stamped on the negated card");
            Play(negate);
            Assert.AreEqual(0, spell.Charging);
            fx.FinishAll();   // (the sparks fade by themselves)
            Assert.AreEqual(0, fx.ActivePieces);
            Assert.AreEqual(0, fx.ActiveCrosses);
            Assert.IsFalse(spell.WasShattered(card), "a negated card that stays on the field does not shatter");
        }

        [Test]
        public void ANegatedCardThatLeavesTheFieldShatters()
        {
            var card = new Card("Test Spell");
            Play(spell.Activate(card, Ghost(Vector2.zero), Vector2.zero, 1, Color.cyan, 1, null, ActivationStyle.Spell));
            Play(spell.Negate(card, true));
            Assert.IsTrue(spell.WasShattered(card));
        }

        [Test]
        public void ABeamFromACardEndsCollapsedWithNothingLeftInTheAir()
        {
            var card = new Card("Test Spell");
            Play(spell.Activate(card, Ghost(Vector2.zero), Vector2.zero, 1, Color.cyan, 1, null, ActivationStyle.Spell));
            Play(spell.BeamTo(card, new Vector2(400, 100)));
            Assert.AreEqual(0, spell.Charging);
            fx.FinishAll();   // (the sparks of the hit fade by themselves)
            Assert.AreEqual(0, fx.ActivePieces);
        }
    }
}
