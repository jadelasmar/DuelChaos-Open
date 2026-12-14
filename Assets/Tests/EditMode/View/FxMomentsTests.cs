using DuelChaos.Engine;
using NUnit.Framework;
using PrimeTween;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The end states of the moments of Phase 1b: a card that leaves the field, is discarded, banished, returned, flipped or turned. Each tween is
    // jumped to its end with Complete(), so these tests do not wait.
    public class FxMomentsTests
    {
        private class Host : MonoBehaviour { }
        private class Counter { public int Hits; }

        private GameObject root;
        private FxView fx;
        private UiTheme previousTheme;
        private bool previousCompact;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            previousCompact = HudView.Compact;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
            Assert.IsNotNull(Ui.Theme, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
            Assert.IsNotNull(prefab, "Assets/Prefabs/Card.prefab (made by DuelChaos > Build Duel UI)");
            ResponseSettings.ResetForTests();
            HudView.Compact = false;
            root = new GameObject("FxMomentsRoot", typeof(RectTransform), typeof(Host));
            fx = new FxView((RectTransform)root.transform, prefab, root.GetComponent<Host>());
        }

        [TearDown]
        public void TearDown()
        {
            fx.FinishAll();
            Object.DestroyImmediate(root);
            Ui.Theme = previousTheme;
            HudView.Compact = previousCompact;
            ResponseSettings.ResetForTests();
        }

        private RectTransform NewChip()
        {
            var chip = new GameObject("Chip", typeof(RectTransform)).GetComponent<RectTransform>();
            chip.SetParent(root.transform, false);
            return chip;
        }

        private static float AlphaOf(CardView view) => view.GetComponent<CanvasGroup>().alpha;

        // ---- a card that moves: turn, fade, bump ----

        [Test]
        public void ACardThatTurnsToItsBackShowsTheBackAtTheEnd()
        {
            var card = new Card("Test Monster");
            var ghost = fx.Ghost(card, true, Vector2.zero, 1, 0);
            Assert.IsTrue(ghost.FaceUp);
            fx.FlyTween(ghost, new Vector2(80, 0), 1, 0, 0.3f, toBack: Ui.Theme.BackFor(0)).Complete();
            Assert.IsFalse(ghost.FaceUp);
            Assert.AreEqual(1f, ((RectTransform)ghost.transform).localScale.x, 1e-4f, "it is not left squeezed");
        }

        [Test]
        public void ACardThatFadesWhileItFliesEndsTransparent()
        {
            var ghost = fx.Ghost(null, false, Vector2.zero, 1, 0);
            fx.FlyTween(ghost, new Vector2(80, 0), 0.2f, 0, 0.3f, fadeTo: 0f).Complete();
            Assert.AreEqual(0f, AlphaOf(ghost), 1e-4f);
        }

        [Test]
        public void ABumpIsGoneAtTheEnd()
        {
            var ghost = fx.Ghost(null, false, new Vector2(30, 40), 0.8f, 0);
            fx.FlyTween(ghost, new Vector2(30, 40), 0.8f, 90, 0.3f, Ease.OutBack, 0f, bump: 0.2f).Complete();
            var rt = (RectTransform)ghost.transform;
            Assert.AreEqual(0.8f, rt.localScale.x, 1e-4f);
            Assert.AreEqual(90f, rt.localEulerAngles.z, 1e-2f);
            Assert.AreEqual(30f, rt.anchoredPosition.x, 1e-3f);
        }

        [Test]
        public void TheSlowMotionOfTheEditorStretchesEveryMovement()
        {
            var ghost = fx.Ghost(null, false, Vector2.zero, 1, 0);
            fx.TimeScale = 1;
            var normal = fx.FlyTween(ghost, new Vector2(80, 0), 1, 0, 0.3f);
            float normalSeconds = normal.duration;
            normal.Stop();
            fx.TimeScale = 4;
            var slow = fx.FlyTween(ghost, new Vector2(80, 0), 1, 0, 0.3f);
            Assert.AreEqual(normalSeconds * 4, slow.duration, 1e-3f);
        }

        // ---- fade out, fracture, implode ----

        [Test]
        public void AFadeOutEndsSmallAndTransparent()
        {
            var ghost = fx.Ghost(null, false, Vector2.zero, 1, 0);
            fx.FadeOut(ghost, 0.02f, 0.3f, Ease.InCubic).Complete();
            Assert.AreEqual(0.02f, ghost.transform.localScale.x, 1e-4f);
            Assert.AreEqual(0f, AlphaOf(ghost), 1e-4f);
        }

        [Test]
        public void AFractureHitsOnceThenTheCardIsGone()
        {
            var ghost = fx.Ghost(null, false, Vector2.zero, 1, 0);
            var counter = new Counter();
            fx.Fracture(ghost, counter, static c => c.Hits++, 0.08f, 0.14f).Complete();
            Assert.AreEqual(1, counter.Hits);
            Assert.AreEqual(0f, AlphaOf(ghost), 1e-4f);
        }

        // ---- fragments, comet, chip ----

        [Test]
        public void FragmentsFlyThenGoBackToThePoolAndAreReused()
        {
            fx.Stream(Vector2.zero, Color.magenta, new Vector2(100, 150), new Vector2(300, 200), 24, true, 0.6f);
            Assert.AreEqual(24, fx.ActivePieces);
            int made = fx.Particles.childCount;
            fx.FinishAll();
            Assert.AreEqual(0, fx.ActivePieces);
            fx.Stream(Vector2.zero, Color.magenta, new Vector2(100, 150), new Vector2(300, 200), 24, true, 0.6f);
            Assert.AreEqual(made, fx.Particles.childCount, "the second break made no new objects");
        }

        [Test]
        public void OnAPhoneAndWhenReducedFewerFragmentsFly()
        {
            fx.Stream(Vector2.zero, Color.white, new Vector2(100, 150), new Vector2(300, 0), 24, true, 0.6f);
            int normal = fx.ActivePieces;
            fx.FinishAll();
            HudView.Compact = true;
            fx.Stream(Vector2.zero, Color.white, new Vector2(100, 150), new Vector2(300, 0), 24, true, 0.6f);
            int phone = fx.ActivePieces;
            fx.FinishAll();
            ResponseSettings.ReduceFx = true;
            fx.Stream(Vector2.zero, Color.white, new Vector2(100, 150), new Vector2(300, 0), 24, true, 0.6f);
            Assert.Less(phone, normal);
            Assert.Less(fx.ActivePieces, normal);
        }

        [Test]
        public void TheChipThatTakesTheFragmentsEndsOnItsOwnScale()
        {
            var chip = NewChip();
            chip.localScale = Vector3.one * 1.5f;
            fx.Stream(Vector2.zero, Color.white, new Vector2(100, 150), new Vector2(300, 0), 12, false, 0.7f, chip);
            fx.FinishAll();
            Assert.AreEqual(1.5f, chip.localScale.x, 1e-4f);
        }

        [Test]
        public void APulseEndsWhereTheChipStarted()
        {
            var chip = NewChip();
            fx.Pulse(chip).Complete();
            Assert.AreEqual(1f, chip.localScale.x, 1e-4f);
        }

        [Test]
        public void ACometFliesThenItsDotsGoBackToThePool()
        {
            var chip = NewChip();
            fx.Comet(Vector2.zero, new Vector2(400, 100), Color.white, 0.35f, chip);
            Assert.Greater(fx.ActivePieces, 0);
            fx.FinishAll();
            Assert.AreEqual(0, fx.ActivePieces);
            Assert.AreEqual(1f, chip.localScale.x, 1e-4f);
        }

        [Test]
        public void AnInwardFlashStartsBigAndGoesBackToThePool()
        {
            var flash = fx.Flash(Vector2.zero, Color.white, 300, 0.3f, ring: true, inward: true);
            var image = fx.Root.GetChild(0).GetComponent<Image>();
            Assert.AreEqual(300f, image.rectTransform.sizeDelta.x, 1e-3f);
            flash.Complete();
            Assert.IsFalse(image.gameObject.activeSelf);
        }

        // ---- flip in place ----

        [Test]
        public void AFlipInPlaceShowsTheFaceAndKeepsItsPlace()
        {
            var card = new Card("Test Monster");
            var ghost = fx.Ghost(card, false, new Vector2(10, 20), 0.7f, 0);
            fx.FlyTween(ghost, new Vector2(10, 20), 0.7f, 0, 0.3f, Ease.OutQuad, 0f, peek: card, bump: 0.15f).Complete();
            var rt = (RectTransform)ghost.transform;
            Assert.IsTrue(ghost.FaceUp);
            Assert.AreEqual(new Vector2(10, 20), rt.anchoredPosition);
            Assert.AreEqual(0.7f, rt.localScale.x, 1e-4f);
            Assert.AreEqual(0.7f, rt.localScale.y, 1e-4f);
        }
    }
}
