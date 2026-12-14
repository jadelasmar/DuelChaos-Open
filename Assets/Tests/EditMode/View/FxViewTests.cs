using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The effects layer: pooled ghosts, labels, flashes and pieces, and the end state of each movement (a tween jumped to its end with Complete()).
    public class FxViewTests
    {
        private class Host : MonoBehaviour { }

        private GameObject root;
        private RectTransform screen;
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
            root = new GameObject("FxTestRoot", typeof(RectTransform), typeof(Host));
            screen = (RectTransform)root.transform;
            fx = new FxView(screen, prefab, root.GetComponent<Host>());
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

        private static int ActiveChildren(Transform parent)
        {
            int count = 0;
            for (int i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i).gameObject.activeSelf) count++;
            return count;
        }

        // ---- ghosts ----

        [Test]
        public void AReleasedGhostIsHiddenAndComesBackInsteadOfANewOne()
        {
            var first = fx.Ghost(null, false, Vector2.zero, 1, 0);
            fx.Release(first);
            Assert.IsFalse(first.gameObject.activeSelf);
            var second = fx.Ghost(null, false, Vector2.zero, 1, 0);
            Assert.AreSame(first, second);
            Assert.AreEqual(1, fx.Root.childCount, "no second object was made");
            Assert.IsTrue(second.gameObject.activeSelf);
        }

        [Test]
        public void AGhostGivenOutAgainStartsClean()
        {
            var ghost = fx.Ghost(null, false, new Vector2(300, 200), 3, 45);
            ghost.SetAlpha(0);
            fx.Release(ghost);
            var again = fx.Ghost(null, false, new Vector2(5, 6), 0.5f, 90);
            var rt = (RectTransform)again.transform;
            Assert.AreEqual(new Vector2(5, 6), rt.anchoredPosition);
            Assert.AreEqual(0.5f, rt.localScale.x, 1e-5f);
            Assert.AreEqual(90f, rt.localEulerAngles.z, 1e-3f);
            Assert.AreEqual(1f, again.GetComponent<CanvasGroup>().alpha);
        }

        [Test]
        public void ReleasingTwiceDoesNotPutTheGhostInThePoolTwice()
        {
            var ghost = fx.Ghost(null, false, Vector2.zero, 1, 0);
            fx.Release(ghost);
            fx.Release(ghost);
            var a = fx.Ghost(null, false, Vector2.zero, 1, 0);
            var b = fx.Ghost(null, false, Vector2.zero, 1, 0);
            Assert.AreNotSame(a, b);
        }

        // ---- movements: the end state ----

        [Test]
        public void AFlightEndsOnItsTarget()
        {
            var ghost = fx.Ghost(null, false, new Vector2(-200, 100), 1, 0);
            fx.FlyTween(ghost, new Vector2(150, -80), 0.6f, 90, 0.3f).Complete();
            var rt = (RectTransform)ghost.transform;
            Assert.AreEqual(150f, rt.anchoredPosition.x, 1e-3f);
            Assert.AreEqual(-80f, rt.anchoredPosition.y, 1e-3f);
            Assert.AreEqual(0.6f, rt.localScale.x, 1e-4f);
            Assert.AreEqual(90f, rt.localEulerAngles.z, 1e-2f);
        }

        [Test]
        public void ADrawnCardThatIsPeekedShowsItsFaceAtTheEnd()
        {
            var card = new Card("Test Monster");
            var ghost = fx.Ghost(null, false, Vector2.zero, 1, 0);
            fx.FlyTween(ghost, new Vector2(100, 0), 1, 0, 0.3f, peek: card).Complete();
            Assert.IsTrue(ghost.FaceUp);
            Assert.AreSame(card, ghost.Card);
            Assert.AreEqual(1f, ((RectTransform)ghost.transform).localScale.x, 1e-4f, "it is not left squeezed");
        }

        private class Counter { public int Hits; }

        [Test]
        public void ASlamSettlesOnTheLandScaleAndPlace()
        {
            var ghost = fx.Ghost(null, false, new Vector2(0, -300), 0.5f, 0);
            var counter = new Counter();
            fx.Slam(ghost, new Vector2(40, 60), 0.8f, 0, 0.24f, 0.1f, counter, static c => c.Hits++).Complete();
            var rt = (RectTransform)ghost.transform;
            Assert.AreEqual(1, counter.Hits, "it calls onLand once");
            Assert.AreEqual(40f, rt.anchoredPosition.x, 1e-3f);
            Assert.AreEqual(60f, rt.anchoredPosition.y, 1e-3f);
            Assert.AreEqual(0.8f, rt.localScale.x, 1e-4f);
        }

        [Test]
        public void AStrikeHitsOnceAndComesBackHome()
        {
            var start = new Vector2(10, -120);
            var ghost = fx.Ghost(null, false, start, 0.7f, 0);
            var counter = new Counter();
            fx.Strike(ghost, new Vector2(10, 220), counter, static c => c.Hits++, 0.1f, 0.24f, 0.06f, 0.18f).Complete();
            var rt = (RectTransform)ghost.transform;
            Assert.AreEqual(1, counter.Hits);
            Assert.AreEqual(start.x, rt.anchoredPosition.x, 1e-3f);
            Assert.AreEqual(start.y, rt.anchoredPosition.y, 1e-3f);
            Assert.AreEqual(0.7f, rt.localScale.x, 1e-4f);
        }

        // ---- flashes, numbers, pieces: pooled ----

        [Test]
        public void AFlashGoesBackToThePoolWhenItEnds()
        {
            var flash = fx.Flash(Vector2.zero, Color.white, 200, 0.3f);
            Assert.AreEqual(1, ActiveChildren(fx.Root));
            flash.Complete();
            Assert.AreEqual(0, ActiveChildren(fx.Root));
            fx.Flash(Vector2.zero, Color.white, 200, 0.3f).Complete();
            Assert.AreEqual(1, fx.Root.childCount, "the second flash used the first one's object");
        }

        [Test]
        public void ReducedEffectsKeepAFlashSoft()
        {
            ResponseSettings.ReduceFx = true;
            fx.Flash(Vector2.zero, new Color(1, 1, 1, 1), 200, 0.3f);
            var image = fx.Root.GetChild(0).GetComponent<Image>();
            Assert.LessOrEqual(image.color.a, FxMath.ReducedFlashAlpha + 1e-4f);
        }

        [Test]
        public void ANumberReusesItsLabel()
        {
            fx.FloatText("-500", Color.red, Vector2.zero).Complete();
            Assert.AreEqual(0, ActiveChildren(fx.Root));
            fx.FloatText("+1000", Color.cyan, Vector2.zero, 64, -1, "LpNumber", 1.5f).Complete();
            Assert.AreEqual(1, fx.Root.childCount, "one label object for two numbers");
        }

        [Test]
        public void ANumberShowsItsTextAndStaysInsideTheLayer()
        {
            fx.FloatText("1,500", Color.white, new Vector2(5000, 5000), 54, 1);
            var label = fx.Root.GetChild(0).GetComponent<TextMeshProUGUI>();
            Assert.AreEqual("1,500", label.text);
            var rect = fx.Root.rect;
            var rt = label.rectTransform;
            Assert.LessOrEqual(rt.anchoredPosition.x + rt.sizeDelta.x / 2, rect.xMax + 1e-3f);
            Assert.LessOrEqual(rt.anchoredPosition.y + rt.sizeDelta.y / 2, rect.yMax + 1e-3f);
        }

        [Test]
        public void PiecesGoBackToThePoolAndAreReused()
        {
            fx.Sparks(Vector2.zero, Color.white, 10);
            Assert.AreEqual(10, fx.ActivePieces);
            int made = fx.Particles.childCount;
            fx.FinishAll();
            Assert.AreEqual(0, fx.ActivePieces);
            fx.Sparks(Vector2.zero, Color.white, 10);
            Assert.AreEqual(made, fx.Particles.childCount, "the second burst made no new objects");
        }

        [Test]
        public void OnAPhoneAndWhenReducedFewerPiecesFly()
        {
            fx.Sparks(Vector2.zero, Color.white, 10);
            int normal = fx.ActivePieces;
            fx.FinishAll();
            HudView.Compact = true;
            fx.Sparks(Vector2.zero, Color.white, 10);
            int phone = fx.ActivePieces;
            fx.FinishAll();
            ResponseSettings.ReduceFx = true;
            fx.Sparks(Vector2.zero, Color.white, 10);
            Assert.Less(phone, normal);
            Assert.Less(fx.ActivePieces, normal);
        }

        // ---- shake ----

        [Test]
        public void AShakeEndsWhereTheScreenStood()
        {
            screen.anchoredPosition = new Vector2(7, 9);
            fx.Shake(screen, HitTier.Heavy);
            Assert.IsTrue(fx.Shaking);
            fx.FinishAll();
            Assert.IsFalse(fx.Shaking);
            Assert.AreEqual(new Vector2(7, 9), screen.anchoredPosition);
        }

        [Test]
        public void AShakeThatIsHitAgainStillEndsWhereTheScreenStood()
        {
            screen.anchoredPosition = new Vector2(7, 9);
            fx.Shake(screen, HitTier.Medium);
            fx.Shake(screen, HitTier.Heavy);
            fx.FinishAll();
            Assert.AreEqual(new Vector2(7, 9), screen.anchoredPosition, "the second hit did not take the shaken place as home");
        }

        [Test]
        public void ReducedEffectsDoNotShake()
        {
            ResponseSettings.ReduceFx = true;
            screen.anchoredPosition = new Vector2(7, 9);
            fx.Shake(screen, HitTier.Heavy);
            Assert.IsFalse(fx.Shaking);
            Assert.AreEqual(new Vector2(7, 9), screen.anchoredPosition);
        }
    }
}
