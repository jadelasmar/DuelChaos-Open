using System.Linq;
using NUnit.Framework;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Stop 4d in the deck builder: a finger held on a card of the deck grid (or the pool drawer) shows that card in the details while it is down; lifting puts the old
    // pick back, and the tap the lift would make does nothing. A tap selects as before.
    public class DeckBuilderHoldTests
    {
        private static ExtendedPointerEventData Finger(EventSystem events) => new ExtendedPointerEventData(events) { pointerType = UIPointerType.Touch, position = new Vector2(50, 50) };

        [SetUp]
        public void SetUp() => Clickable.ForgetHold();

        [TearDown]
        public void TearDown() { Tween.StopAll(); Clickable.ForgetHold(); }

        private static void Settle(ScreenCoverageTests.Screens s)
        {
            foreach (var rect in s.Screen.GetComponentsInChildren<RectTransform>(true)) Tween.CompleteAll(rect);
        }

        // The entry indexes of the cards (not the headers) of the deck grid.
        private static int[] Cards(DeckBuilderView view) => Enumerable.Range(0, view.Model.Entries.Count).Where(i => !view.Model.Entries[i].IsHeader).ToArray();

        [Test]
        public void HoldingAGridCardShowsItAndLiftingBringsTheOldPickBackWithoutSelectingTheHeldOne()
        {
            var events = new GameObject("Events", typeof(EventSystem)).GetComponent<EventSystem>();
            try
            {
                using (var screens = new ScreenCoverageTests.Screens(1920, 1080, false, false))
                {
                    var view = new DeckBuilderView(screens.Screen, _ => { }, screens.Decks.LoadAll().First(d => d.name == "My Jad").id, screens.Decks, picture: card => null);
                    Settle(screens);
                    var entries = view.Model.Entries;
                    var cards = Cards(view);
                    Assert.Greater(cards.Length, 5);
                    string first = entries[cards[0]].Code, held = entries[cards[3]].Code;

                    TapCell(view, cards[0], events);
                    Assert.AreEqual(first, view.Model.SelectedCode, "a tap selects");
                    Assert.AreEqual(entries[cards[0]].Text, view.DetailName.text);

                    var clickable = view.DeckGrid.CellOf(cards[3]).GetComponentInChildren<Clickable>();
                    var finger = Finger(events);
                    clickable.OnPointerDown(finger);
                    Tween.CompleteAll(clickable);   // 0.3 s
                    Assert.IsTrue(view.Peeking);
                    Assert.AreEqual(entries[cards[3]].Text, view.DetailName.text, "the details show the held card");
                    clickable.OnPointerUp(finger);
                    clickable.GetComponent<Button>().OnPointerClick(finger);   // the click the event system sends after the lift
                    Assert.IsFalse(view.Peeking);
                    Assert.AreEqual(first, view.Model.SelectedCode, "the old pick is back and the held card was not selected");
                    Assert.AreEqual(entries[cards[0]].Text, view.DetailName.text);

                    TapCell(view, cards[3], events);
                    Assert.AreEqual(held, view.Model.SelectedCode, "a short tap still selects");
                }
            }
            finally { Object.DestroyImmediate(events.gameObject); }
        }

        [Test]
        public void ADragOverTheGridOpensNothing()
        {
            var events = new GameObject("Events", typeof(EventSystem)).GetComponent<EventSystem>();
            try
            {
                using (var screens = new ScreenCoverageTests.Screens(1920, 1080, false, false))
                {
                    var view = new DeckBuilderView(screens.Screen, _ => { }, screens.Decks.LoadAll().First(d => d.name == "My Jad").id, screens.Decks, picture: card => null);
                    Settle(screens);
                    var clickable = view.DeckGrid.CellOf(Cards(view)[2]).GetComponentInChildren<Clickable>();
                    var finger = Finger(events);
                    string before = view.Model.SelectedCode;
                    clickable.OnPointerDown(finger);
                    finger.position += new Vector2(0, 90);   // the grid scrolls
                    Tween.CompleteAll(clickable);
                    Assert.IsFalse(view.Peeking);
                    Assert.AreEqual(before, view.Model.SelectedCode);
                    clickable.OnPointerUp(finger);
                }
            }
            finally { Object.DestroyImmediate(events.gameObject); }
        }

        // A short tap: down, up, then the click of the Button under the same finger.
        private static void TapCell(DeckBuilderView view, int index, EventSystem events)
        {
            var clickable = view.DeckGrid.CellOf(index).GetComponentInChildren<Clickable>();
            var finger = Finger(events);
            clickable.OnPointerDown(finger);
            clickable.OnPointerUp(finger);
            clickable.GetComponent<Button>().OnPointerClick(finger);
        }
    }
}
