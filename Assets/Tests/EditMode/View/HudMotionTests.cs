using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using PrimeTween;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Phase 2b part B: the motion of the HUD on PrimeTween. The LP numbers flip without making garbage, the toast fades, the menus and start screens come in
    // with one short fade and slide, and the Instant speed (MotionScale 0) shows every end state at once.
    public class HudMotionTests
    {
        private static RectTransform Find(HudRig rig, string name) =>
            rig.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == name);

        private static void Finish(RectTransform rect)
        {
            Tween.CompleteAll(rect);
            Tween.CompleteAll(rect.GetComponent<CanvasGroup>());
        }

        // ---- the split-flap LP number ----

        private static SplitFlapNumber MakeFlaps(HudRig rig) => new SplitFlapNumber(rig.Root, Ui.Theme.displayFont, 34, Ui.Theme.raised, Color.cyan);

        [Test]
        [Category("MotionFlaps")]
        public void ShowingTheSameNumberAgainMakesNoGarbage()
        {
            using (var rig = new HudRig(1280, 720, false, true))
            {
                var flaps = MakeFlaps(rig);
                flaps.Show(8000, snap: true);
                for (int i = 0; i < 20; i++) flaps.Show(8000, snap: false);   // warm up
                long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) flaps.Show(8000, snap: false); });
                Assert.AreEqual(0, made, "bytes made by 1000 calls with an unchanged number");
            }
        }

        [Test]
        [Category("MotionFlaps")]
        public void ANewNumberFlipsToItsEndAndAnInstantSpeedShowsItAtOnce()
        {
            using (var rig = new HudRig(1280, 720, false, true))
            {
                var flaps = MakeFlaps(rig);
                flaps.Show(8000, snap: true);
                Assert.AreEqual(" 8,000", flaps.Shown);
                flaps.Show(7250, snap: false);
                Assert.AreEqual(" 8,000", flaps.Shown, "a flip takes time: nothing changes the same frame");
                flaps.Finish();
                Assert.AreEqual(" 7,250", flaps.Shown, "every flip ended");

                float speed = SplitFlapNumber.Speed;
                try
                {
                    SplitFlapNumber.Speed = 1000;   // the Instant animation speed
                    flaps.Show(16000, snap: false);
                    Assert.AreEqual("16,000", flaps.Shown);
                }
                finally { SplitFlapNumber.Speed = speed; }
            }
        }

        [Test]
        [Category("MotionFlaps")]
        public void ADigitCellCountsThroughTheDigitsInBetween()
        {
            using (var rig = new HudRig(1280, 720, false, true))
            {
                var flaps = MakeFlaps(rig);
                flaps.Show(8000, snap: true);
                flaps.Show(9000, snap: false);
                flaps.Finish();
                Assert.AreEqual(" 9,000", flaps.Shown);
                flaps.Show(0, snap: false);
                flaps.Finish();
                Assert.AreEqual("     0", flaps.Shown);
            }
        }

        // The HUD's own per-frame work: with the numbers at rest, a frame makes no garbage (no string made for a number that did not change).
        [Test]
        [Category("MotionFlaps")]
        public void AFrameOfTheHudWithTheLifePointsAtRestMakesNoGarbage()
        {
            using (var rig = new HudRig(1280, 720, false, true))
            {
                var decks = new[] { new[] { Deck() }, new[] { Deck() } };
                var engine = new DuelEngine(decks, 8000);
                engine.Start();
                rig.Hud.Refresh(engine, engine.ActiveSeat, 8000, Phase.Main1, true);
                for (int i = 0; i < 40; i++) rig.Hud.Tick(0.016f);
                Tween.CompleteAll(null);
                for (int i = 0; i < 40; i++) rig.Hud.Tick(0.016f);   // (the flips of the first numbers are over)
                long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) rig.Hud.Tick(0.016f); });
                Assert.AreEqual(0, made, "bytes made by 1000 frames");
            }
        }

        private static List<Card> Deck()
        {
            var deck = new List<Card>();
            while (deck.Count < DuelEngine.MinDeckSize) deck.Add(new Card("Filler " + deck.Count));
            return deck;
        }

        // ---- the toast ----

        [Test]
        [Category("MotionToast")]
        public void AToastFadesInAndGoesWhenItsTimeIsOver()
        {
            using (var rig = new HudRig(1280, 720, false, true, motionScale: 1))
            {
                rig.Hud.Toast("Not now.");
                Assert.IsTrue(rig.Hud.ToastVisible);
                Assert.Less(rig.Hud.ToastAlpha, 1f, "it fades in");
                rig.Hud.FinishToast();
                Assert.IsFalse(rig.Hud.ToastVisible, "its time is over");
            }
        }

        [Test]
        [Category("MotionToast")]
        public void AToastAtTheInstantSpeedIsThereAtOnceAndStillGoes()
        {
            using (var rig = new HudRig(1280, 720, false, true, motionScale: 0))
            {
                rig.Hud.Toast("Not now.");
                Assert.IsTrue(rig.Hud.ToastVisible);
                Assert.AreEqual(1f, rig.Hud.ToastAlpha, "no fade");
                rig.Hud.FinishToast();
                Assert.IsFalse(rig.Hud.ToastVisible, "a toast is still a timed message at the Instant speed");
            }
        }

        [Test]
        [Category("MotionToast")]
        public void ASecondToastTakesTheFirstOnesPlace()
        {
            using (var rig = new HudRig(1280, 720, false, true, motionScale: 1))
            {
                rig.Hud.Toast("First.");
                rig.Hud.Toast("Second.");
                var text = Find(rig, "WhyNotToast").GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                StringAssert.Contains("Second.", text.text);
                rig.Hud.FinishToast();
                Assert.IsFalse(rig.Hud.ToastVisible, "one timer: the first toast's end does not hide the second early or leave it up");
                rig.Hud.FinishToast();   // nothing left to end: no error
            }
        }

        // ---- the gear menu and the start screens ----

        [Test]
        [Category("MotionScreens")]
        public void TheGearMenuComesInWithAFadeAndASlide()
        {
            using (var rig = new HudRig(1280, 720, false, true, motionScale: 1))
            {
                var menu = Find(rig, "Menu");
                float homeY = menu.anchoredPosition.y;
                rig.Hud.ToggleMenu();
                var group = menu.GetComponent<CanvasGroup>();
                Assert.IsNotNull(group, "a CanvasGroup fades it");
                Assert.AreEqual(0f, group.alpha, 0.001f);
                Assert.Less(menu.anchoredPosition.y, homeY, "it starts a little lower");
                Finish(menu);
                Assert.AreEqual(1f, group.alpha, 0.001f);
                Assert.AreEqual(homeY, menu.anchoredPosition.y, 0.001f);
            }
        }

        [Test]
        [Category("MotionScreens")]
        public void TheGearMenuAtTheInstantSpeedIsThereAtOnce()
        {
            using (var rig = new HudRig(1280, 720, false, true, motionScale: 0))
            {
                var menu = Find(rig, "Menu");
                float homeY = menu.anchoredPosition.y;
                rig.Hud.ToggleMenu();
                var group = menu.GetComponent<CanvasGroup>();
                Assert.AreEqual(1f, group == null ? 1f : group.alpha, 0.001f);
                Assert.AreEqual(homeY, menu.anchoredPosition.y, 0.001f);
                Assert.IsTrue(menu.gameObject.activeSelf);
            }
        }

        [TestCase(1f)]
        [TestCase(0f)]
        [Category("MotionScreens")]
        public void TheModePickerAndTheDeckPickComeInWithOneFadeAndSlideAndInstantSkipsIt(float motionScale)
        {
            var previousTheme = Ui.Theme;
            float previousMotion = CardFeel.MotionScale;
            var previousOpen = StartScreens.Open;
            var host = new GameObject("ScreenHost", typeof(RectTransform));
            try
            {
                Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
                CardFeel.MotionScale = motionScale;
                var screen = (RectTransform)host.transform;
                new ModePicker(screen, _ => { });
                new DeckBuilderView(screen, _ => { }, null, new DeckStore(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "duelchaos-none-" + System.Guid.NewGuid().ToString("N"))));
                foreach (var name in new[] { "ModePicker", "DeckBuilder" })
                {
                    var root = screen.Cast<RectTransform>().First(r => r.name == name);
                    var group = root.GetComponent<CanvasGroup>();
                    if (motionScale > 0)
                    {
                        Assert.IsNotNull(group, name + " fades");
                        Assert.AreEqual(0f, group.alpha, 0.001f, name + " starts clear");
                        Assert.AreEqual(-ScreenTransition.Slide, root.anchoredPosition.y, 0.001f, name + " starts a little lower");
                        Finish(root);
                        Assert.AreEqual(1f, group.alpha, 0.001f);
                        Assert.AreEqual(0f, root.anchoredPosition.y, 0.001f);
                    }
                    else
                    {
                        Assert.AreEqual(1f, group == null ? 1f : group.alpha, 0.001f, name + " is shown at once");
                        Assert.AreEqual(0f, root.anchoredPosition.y, 0.001f);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                Ui.Theme = previousTheme;
                CardFeel.MotionScale = previousMotion;
                StartScreens.Open = previousOpen;
            }
        }
    }
}
