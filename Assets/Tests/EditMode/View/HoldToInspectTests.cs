using NUnit.Framework;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DuelChaos.View.Tests
{
    // Stop 4d: hold to inspect. A finger held on a card for 0.3 s calls the hover (the card viewer opens) and lifting it closes it; a tap does what it did; a drag does not
    // open anything. The timer is a PrimeTween delay, so a test completes it by hand instead of waiting.
    public class HoldToInspectTests
    {
        private GameObject go;
        private Clickable clickable;
        private EventSystem events;
        private int clicks, hoverStarts, hoverEnds, helds, holdEnds;

        [SetUp]
        public void SetUp()
        {
            Clickable.ForgetHold();
            events = new GameObject("Events", typeof(EventSystem)).GetComponent<EventSystem>();
            go = new GameObject("Card", typeof(RectTransform));
            clickable = go.AddComponent<Clickable>();
            clicks = hoverStarts = hoverEnds = helds = holdEnds = 0;
            clickable.Clicked = () => clicks++;
            clickable.HoverStart = () => hoverStarts++;
            clickable.HoverEnd = () => hoverEnds++;
            clickable.Held = () => helds++;
            clickable.HoldEnd = () => holdEnds++;
        }

        [TearDown]
        public void TearDown()
        {
            Tween.StopAll();
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(events.gameObject);
            Clickable.ForgetHold();
        }

        private PointerEventData Finger(Vector2 at) => new ExtendedPointerEventData(events) { pointerType = UIPointerType.Touch, position = at };
        private PointerEventData Mouse(Vector2 at) => new ExtendedPointerEventData(events) { pointerType = UIPointerType.MouseOrPen, position = at };

        private void TimeIsUp() => Tween.CompleteAll(clickable);

        [Test]
        public void HoldingAFingerOpensTheInfoAndLiftingItCloses()
        {
            var finger = Finger(new Vector2(100, 100));
            clickable.OnPointerEnter(finger);
            clickable.OnPointerDown(finger);
            Assert.AreEqual(0, hoverStarts, "nothing opens at the touch itself");
            TimeIsUp();
            Assert.AreEqual(1, hoverStarts, "the hold opens what the hover shows");
            Assert.AreEqual(1, helds);
            Assert.IsTrue(clickable.Holding);
            Assert.AreEqual(0, hoverEnds + holdEnds, "it stays open while the finger is down");

            clickable.OnPointerUp(finger);
            Assert.AreEqual(1, hoverEnds);
            Assert.AreEqual(1, holdEnds, "lifting closes it");
            Assert.IsFalse(clickable.Holding);
        }

        [Test]
        public void ATapStillClicksAndOpensNothing()
        {
            var finger = Finger(new Vector2(100, 100));
            clickable.OnPointerEnter(finger);
            clickable.OnPointerDown(finger);
            clickable.OnPointerUp(finger);
            clickable.OnPointerClick(finger);
            clickable.OnPointerExit(finger);
            TimeIsUp();   // the timer was stopped by the lift: it must not fire late
            Assert.AreEqual(1, clicks, "the tap does what it did");
            Assert.AreEqual(0, hoverStarts + hoverEnds + helds + holdEnds, "no info for a tap");
            Assert.IsFalse(Clickable.ClickFollowsHold);
        }

        [Test]
        public void AHoldDoesNotAlsoDoWhatATapDoesWhenTheFingerLifts()
        {
            var finger = Finger(new Vector2(100, 100));
            clickable.OnPointerDown(finger);
            TimeIsUp();
            clickable.OnPointerUp(finger);
            Assert.IsTrue(Clickable.ClickFollowsHold, "a Button under the same finger can tell that its click is the end of a hold");
            clickable.OnPointerClick(finger);
            Assert.AreEqual(0, clicks, "the click that follows a hold is swallowed");

            clickable.OnPointerDown(finger);   // the next tap is a tap again
            clickable.OnPointerUp(finger);
            clickable.OnPointerClick(finger);
            Assert.AreEqual(1, clicks);
            Assert.IsFalse(Clickable.ClickFollowsHold);
        }

        [Test]
        public void AFingerThatMovesBeforeTheTimeIsUpIsADragAndOpensNothing()
        {
            var finger = Finger(new Vector2(100, 100));
            clickable.OnPointerDown(finger);
            finger.position = new Vector2(100 + Clickable.MoveLimit * 3, 100);   // a scroll starts
            TimeIsUp();
            Assert.AreEqual(0, hoverStarts + helds, "a drag does not open the info");
            clickable.OnPointerUp(finger);
            Assert.AreEqual(0, hoverEnds + holdEnds);

            var other = Finger(new Vector2(100, 100));
            clickable.OnPointerDown(other);
            other.dragging = true;   // a ScrollRect took the drag
            TimeIsUp();
            Assert.AreEqual(0, hoverStarts + helds, "a drag the scroll view took does not open it either");
        }

        [Test]
        public void ASmallWobbleOfTheFingerIsStillAHold()
        {
            var finger = Finger(new Vector2(100, 100));
            clickable.OnPointerDown(finger);
            finger.position = new Vector2(104, 98);
            TimeIsUp();
            Assert.AreEqual(1, helds);
        }

        [Test]
        public void ATouchHasNoHoverSoEnteringAndLeavingDoNothingButAMouseKeepsItsHover()
        {
            var finger = Finger(Vector2.zero);
            clickable.OnPointerEnter(finger);
            clickable.OnPointerExit(finger);
            Assert.AreEqual(0, hoverStarts + hoverEnds, "a touch has only the hold");

            var mouse = Mouse(Vector2.zero);
            clickable.OnPointerEnter(mouse);
            clickable.OnPointerDown(mouse);
            TimeIsUp();
            Assert.AreEqual(1, hoverStarts, "a mouse hovers as before");
            Assert.AreEqual(0, helds, "and a held mouse button is no hold");
            clickable.OnPointerUp(mouse);
            clickable.OnPointerClick(mouse);
            clickable.OnPointerExit(mouse);
            Assert.AreEqual(1, clicks, "a mouse click is a click");
            Assert.AreEqual(1, hoverEnds);
        }

        [Test]
        public void TheHoldTimeIsAboutAThirdOfASecond()
        {
            Assert.AreEqual(0.3f, Clickable.HoldSeconds, 0.0001f);
        }

        [Test]
        public void DisablingTheObjectCancelsAHoldInProgress()
        {
            var finger = Finger(new Vector2(100, 100));
            clickable.OnPointerDown(finger);
            go.SetActive(false);
            TimeIsUp();
            Assert.AreEqual(0, helds);
            Assert.IsFalse(clickable.Holding);
        }
    }
}
