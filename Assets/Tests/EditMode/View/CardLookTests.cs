using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Phase 2c-2: cards in the Two Worlds style. Every card has a resting shadow and a rim light; the four highlights a player must tell apart
    // (selectable, selected, targeted, attacker) differ in colour AND in shape AND in motion, so they read without colour; the destruction moment
    // uses the same edge colours as the cards.
    public class CardLookTests
    {
        private class Host : MonoBehaviour { }

        private static readonly CardState[] Told = { CardState.Selectable, CardState.Selected, CardState.Targeted, CardState.Attacker };

        private UiTheme previousTheme;
        private bool previousIdle;
        private GameObject host;
        private FxView fx;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            previousIdle = CardView.IdleMotion;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
            Assert.IsNotNull(prefab, "Assets/Prefabs/Card.prefab (made by DuelChaos > Build Duel UI)");
            host = new GameObject("CardLookHost", typeof(RectTransform), typeof(Host));
            fx = new FxView((RectTransform)host.transform, prefab, host.GetComponent<Host>());
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
            Ui.Theme = previousTheme;
            CardView.IdleMotion = previousIdle;
        }

        private static string Rgb(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ---- the four highlights ----

        [Test]
        [Category("CardHighlights")]
        public void EveryPairOfTheFourHighlightsDiffersInColourShapeAndMotion()
        {
            var problems = (from a in Told
                            from b in Told
                            where a < b
                            let la = CardView.LookOf(a, Ui.Theme)
                            let lb = CardView.LookOf(b, Ui.Theme)
                            where Rgb(la.Colour) == Rgb(lb.Colour) || la.Shape == lb.Shape || la.Motion == lb.Motion
                            select $"{a} / {b}: colour {Rgb(la.Colour)}/{Rgb(lb.Colour)}, shape {la.Shape}/{lb.Shape}, motion {la.Motion}/{lb.Motion}").ToList();
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        [Category("CardHighlights")]
        public void OnlyTheAttackerHaloUsesTheRiftLight()
        {
            foreach (CardState state in System.Enum.GetValues(typeof(CardState)))
            {
                if (state == CardState.Attacker) { Assert.AreEqual(Rgb(Ui.Theme.critical), Rgb(CardView.LookOf(state, Ui.Theme).Colour)); continue; }
                Assert.AreNotEqual(Rgb(Ui.Theme.critical), Rgb(CardView.LookOf(state, Ui.Theme).Colour), state.ToString());
            }
        }

        [Test]
        [Category("CardHighlights")]
        public void EachShapeIsItsOwnSprite()
        {
            var sprites = Told.Select(s => FxSprites.HighlightSprite(CardView.LookOf(s, Ui.Theme).Shape)).ToList();
            Assert.IsTrue(sprites.All(s => s != null));
            Assert.AreEqual(sprites.Count, sprites.Distinct().Count(), "four different sprites");
        }

        [Test]
        [Category("CardHighlights")]
        public void SetStateDrawsTheLookOfTheState()
        {
            var view = fx.Ghost(new Card("Look Monster"), true, Vector2.zero, 1, 0);
            var glow = view.GetComponentsInChildren<Image>(true).First(i => i.name == "Glow");
            foreach (var state in Told)
            {
                view.SetState(state);
                var look = CardView.LookOf(state, Ui.Theme);
                Assert.AreSame(FxSprites.HighlightSprite(look.Shape), glow.sprite, state + " sprite");
                Assert.AreEqual(Rgb(look.Colour), Rgb(glow.color), state + " colour");
                Assert.AreEqual(look.Lift > 0, view.StateLift > 0, state + " lift");
            }
        }

        [TestCase(HighlightMotion.Breathe)]
        [TestCase(HighlightMotion.Steady)]
        [TestCase(HighlightMotion.PulseIn)]
        [TestCase(HighlightMotion.Charge)]
        [Category("CardHighlights")]
        public void AtTheInstantSpeedEveryHighlightStandsStill(HighlightMotion motion)
        {
            for (float t = 0; t < 3; t += 0.37f)
            {
                var beat = CardView.HighlightBeat(motion, t, idleMotion: false);
                Assert.AreEqual(1f, beat.alpha, 1e-4f);
                Assert.AreEqual(1f, beat.scale, 1e-4f);
            }
        }

        [Test]
        [Category("CardHighlights")]
        public void TheMotionsReallyMoveDifferently()
        {
            float Spread(HighlightMotion m, bool scale) =>
                Enumerable.Range(0, 60).Select(i => scale ? CardView.HighlightBeat(m, i * 0.05f, true).scale : CardView.HighlightBeat(m, i * 0.05f, true).alpha)
                          .Aggregate((min: 9f, max: -9f), (acc, v) => (Mathf.Min(acc.min, v), Mathf.Max(acc.max, v)), acc => acc.max - acc.min);
            Assert.Greater(Spread(HighlightMotion.Breathe, false), 0.1f, "breathe: the brightness moves");
            Assert.AreEqual(0f, Spread(HighlightMotion.Breathe, true), 1e-4f, "breathe: the size stays");
            Assert.AreEqual(0f, Spread(HighlightMotion.Steady, false) + Spread(HighlightMotion.Steady, true), 1e-4f, "steady");
            Assert.Greater(Spread(HighlightMotion.PulseIn, true), 0.02f, "pulse: the shape closes in on the card");
            Assert.Greater(Spread(HighlightMotion.Charge, false), 0.2f, "charge: a quick flicker");
        }

        // ---- shadow and rim ----

        [TestCase(true)]
        [TestCase(false)]
        [Category("CardDecor")]
        public void EveryCardHasARestingShadowUnderItAndARimLight(bool faceUp)
        {
            var card = new Card("Decor Monster");
            var view = fx.Ghost(card, faceUp, Vector2.zero, 1, 0);
            var images = view.GetComponentsInChildren<Image>(true);
            var shadow = images.FirstOrDefault(i => i.name == "RestShadow");
            var rim = images.FirstOrDefault(i => i.name == "Rim");
            Assert.IsNotNull(shadow, "RestShadow");
            Assert.IsNotNull(rim, "Rim");
            Assert.IsFalse(shadow.raycastTarget || rim.raycastTarget, "neither takes a click");
            Assert.AreEqual(view.transform, shadow.transform.parent, "the shadow lies on the card's root");
            Assert.Less(shadow.transform.GetSiblingIndex(), images.First(i => i.name == "Glow").transform.GetSiblingIndex(), "under the highlight and the card");
            Assert.Greater(shadow.color.a, 0.2f);
            Assert.AreEqual(Rgb(CardView.EdgeColour(card, faceUp, Ui.Theme)), Rgb(rim.color));
            Assert.That(rim.color.a, Is.InRange(0.2f, 0.8f), "a light edge, not a frame");
            Assert.AreEqual(rim.transform.parent.childCount - 1, rim.transform.GetSiblingIndex(), "over the face and the back");
        }

        [Test]
        [Category("CardDecor")]
        public void ACardShowsItsShadowAndRimOnceHoweverOftenItIsRedrawn()
        {
            var card = new Card("Decor Monster");
            var view = fx.Ghost(card, true, Vector2.zero, 1, 0);
            for (int i = 0; i < 5; i++) view.Show(card, i % 2 == 0);
            var images = view.GetComponentsInChildren<Image>(true);
            Assert.AreEqual(1, images.Count(i => i.name == "RestShadow"));
            Assert.AreEqual(1, images.Count(i => i.name == "Rim"));
        }

        [Test]
        [Category("CardDecor")]
        public void TheEdgeOfAFaceUpCardIsItsFrameColourAndOfAFaceDownCardTheNeutralLine()
        {
            var card = new Card("Decor Monster");
            Assert.AreEqual(Rgb(Ui.Theme.Layout.Get(CardLayout.FrameOf(card)).C1), Rgb(CardView.EdgeColour(card, true, Ui.Theme)));
            Assert.AreEqual(Rgb(Ui.Theme.focus), Rgb(CardView.EdgeColour(card, false, Ui.Theme)), "a back: the glass edge");
        }

        // ---- the destruction moment ----

        [Test]
        [Category("CardDestroy")]
        public void TheFragmentsOfADestroyedCardTakeItsOwnEdgeColour()
        {
            var destroyed = new Card("Broken Monster");
            var own = Rgb(CardView.EdgeColour(destroyed, true, Ui.Theme));
            Assert.AreEqual(own, Rgb(DuelController.DestroyColourFor(destroyed, true, Ui.Theme)), "its own edge");
            Assert.AreEqual(own, Rgb(DuelController.DestroyColourFor(destroyed, true, Ui.Theme)), "its own edge, not the foe colour in a battle");
            Assert.AreEqual(Rgb(CardView.EdgeColour(destroyed, false, Ui.Theme)), Rgb(DuelController.DestroyColourFor(destroyed, false, Ui.Theme)), "face-down: the back's edge");
            Assert.AreEqual(own, Rgb(DuelController.DestroyColourFor(destroyed, true, Ui.Theme)));
        }
    }
}
