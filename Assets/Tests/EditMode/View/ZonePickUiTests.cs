using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using DuelChaos.Tests.Support;

namespace DuelChaos.View.Tests
{
    // The zone-choice question (on the test-only ZoneBlocker card): the bar, the taps on the zones, the answer, and the tap targets of its two buttons on a phone and on a desktop.
    public class ZonePickUiTests
    {
        // The real engine of the rig with a ZoneBlocker activated: its zone question is pending.
        private static PromptView OpenQuestion(ScreenCoverageTests.Screens s, out Card card)
        {
            var engine = s.Engine;
            var seat = engine.Teams[0].Seats[0];
            card = ZoneBlocker.Make();
            engine.DebugAddToHand(seat, card);
            engine.Activate(card);
            Assert.AreEqual(PromptType.ChooseZones, engine.PendingPrompt.Type);
            var prompts = new PromptView(s.Screen, s.Prefab, send => send(engine), HudView.LeftWidth, HudView.BoardWidthFor(s.Rig.Metrics.SafeWidth));
            engine.PendingPrompt.CanCancel = true;
            prompts.Show(engine.PendingPrompt, engine, false, _ => true);
            return prompts;
        }

        private static Button ButtonNamed(ScreenCoverageTests.Screens s, string name) =>
            s.Screen.GetComponentsInChildren<Button>(false).First(b => b.name == name);

        private static Rect HitRect(ScreenCoverageTests.Screens s, Graphic graphic)
        {
            var rect = s.Rig.InRoot(graphic.rectTransform);
            var p = graphic.raycastPadding;   // left, bottom, right, top
            return Rect.MinMaxRect(rect.xMin + p.x, rect.yMin + p.y, rect.xMax - p.z, rect.yMax - p.w);
        }

        [Test]
        public void TheBarOpensWithTheQuestionAndCountsThePickedZones()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var prompts = OpenQuestion(s, out _);
                Assert.IsTrue(prompts.IsOpen);
                Assert.IsTrue(prompts.IsZonePick);
                Assert.AreEqual(10, prompts.PromptZones.Count);
                var first = prompts.PromptZones[0];
                var second = prompts.PromptZones[7];

                prompts.ZoneClicked(first.Seat, first.Index);
                Assert.IsTrue(prompts.IsZonePicked(0));
                prompts.ZoneClicked(second.Seat, second.Index);
                Assert.IsTrue(prompts.IsZonePicked(7));
                prompts.ZoneClicked(first.Seat, first.Index);   // a second tap drops it
                Assert.IsFalse(prompts.IsZonePicked(0));
            }
        }

        [Test]
        public void ConfirmAnswersWithThePickedZones_AndTheEngineBlocksThem()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var prompts = OpenQuestion(s, out var card);
                var zones = prompts.PromptZones.ToList();
                prompts.ZoneClicked(zones[2].Seat, zones[2].Index);
                prompts.ZoneClicked(zones[8].Seat, zones[8].Index);

                ButtonNamed(s, "Confirm").onClick.Invoke();

                Assert.IsNull(s.Engine.PendingPrompt, "the question is answered");
                Assert.IsTrue(zones[2].Seat.IsMonsterZoneBlocked(zones[2].Index));
                Assert.IsTrue(zones[8].Seat.IsMonsterZoneBlocked(zones[8].Index));
                Assert.AreEqual(Zone.SpellTrapZone, card.Zone, "a Continuous Spell stays");
            }
        }

        [Test]
        public void ConfirmWithTooFewZones_IsRefusedByTheEngine_AndTheQuestionStaysOpen()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var prompts = OpenQuestion(s, out _);
                prompts.ZoneClicked(prompts.PromptZones[0].Seat, prompts.PromptZones[0].Index);

                Assert.Throws<System.InvalidOperationException>(() => ButtonNamed(s, "Confirm").onClick.Invoke());
                Assert.IsNotNull(s.Engine.PendingPrompt);
            }
        }

        [Test]
        public void ATapOnAPlaceThatIsNotAZoneOfTheQuestion_ChangesNothing()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var prompts = OpenQuestion(s, out _);
                prompts.ZoneClicked(s.Engine.Teams[0].Seats[0], 99);   // not a zone of the question
                prompts.ZoneClicked(s.Engine.Teams[1].Seats[0], -1);

                Assert.IsFalse(Enumerable.Range(0, prompts.PromptZones.Count).Any(prompts.IsZonePicked));
            }
        }

        [TestCaseSource(typeof(CompactHudTests), nameof(CompactHudTests.CompactCases))]
        [Category("TapZoneBar")]
        public void OnAPhoneTheTwoButtonsOfTheBarTakeA64UnitTap_InsideTheScreen_WithAGapBetweenThem(int w, int h, bool notch, bool compact)
        {
            using (var s = new ScreenCoverageTests.Screens(w, h, notch, compact))
            {
                OpenQuestion(s, out _);
                AssertTapTargets(s);
            }
        }

        [Test]
        public void OnADesktopTheTwoButtonsAreTall_Too()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                OpenQuestion(s, out _);
                AssertTapTargets(s);
            }
        }

        private static void AssertTapTargets(ScreenCoverageTests.Screens s)
        {
            var cancel = HitRect(s, ButtonNamed(s, "Cancel").targetGraphic);
            var confirm = HitRect(s, ButtonNamed(s, "Confirm").targetGraphic);
            var screen = s.Screen.rect;
            foreach (var hit in new[] { cancel, confirm })
            {
                Assert.GreaterOrEqual(hit.width, 64f - 0.01f, "hit width");
                Assert.GreaterOrEqual(hit.height, 64f - 0.01f, "hit height");
                Assert.GreaterOrEqual(hit.xMin, screen.xMin - 0.01f, "inside the safe area, left");
                Assert.GreaterOrEqual(hit.yMin, screen.yMin - 0.01f, "inside the safe area, bottom");
                Assert.LessOrEqual(hit.xMax, screen.xMax + 0.01f, "inside the safe area, right");
                Assert.LessOrEqual(hit.yMax, screen.yMax + 0.01f, "inside the safe area, top");
            }
            Assert.IsFalse(cancel.Overlaps(confirm), "the two hit areas do not touch");
            float gap = Mathf.Max(confirm.xMin - cancel.xMax, cancel.xMin - confirm.xMax);
            Assert.GreaterOrEqual(gap, 6f, "a gap of at least 6 units between the buttons");
        }
    }
}
