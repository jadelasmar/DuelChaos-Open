using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // A slider in a scroll view: a vertical drag scrolls the view and leaves the value alone, a horizontal drag or a tap is the slider's.
    public class ScrollableSliderTests
    {
        private GameObject root, events;
        private ScrollRect scroll;
        private Slider slider;
        private RectTransform sliderRect;

        [SetUp]
        public void SetUp()
        {
            events = new GameObject("Events", typeof(EventSystem));
            root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            ((RectTransform)root.transform).sizeDelta = new Vector2(800, 600);
            var view = Rect("View", root.transform, new Vector2(0, 0), new Vector2(400, 200));
            var content = Rect("Content", view, new Vector2(0, 0), new Vector2(400, 1000));
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = view; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            sliderRect = Rect("Slider", content, new Vector2(0, 0), new Vector2(400, 56));
            sliderRect.anchorMin = sliderRect.anchorMax = sliderRect.pivot = new Vector2(0, 1);
            sliderRect.anchoredPosition = new Vector2(0, -100);
            var handle = Rect("Handle", sliderRect, new Vector2(0, 0), new Vector2(16, 16));
            slider = sliderRect.gameObject.AddComponent<ScrollableSlider>();
            slider.handleRect = handle;
            slider.minValue = 0; slider.maxValue = 1; slider.SetValueWithoutNotify(0);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(events);
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = pos; rect.sizeDelta = size;
            return rect;
        }

        private PointerEventData At(Vector2 screen, Vector2 press) => new PointerEventData(EventSystem.current) { position = screen, pressPosition = press, button = PointerEventData.InputButton.Left };

        private Vector2 SliderPoint(float fraction)
        {
            var corners = new Vector3[4];
            sliderRect.GetWorldCorners(corners);
            return new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, fraction), (corners[0].y + corners[2].y) / 2);
        }

        [Test]
        public void ATapSetsTheValueOnRelease()
        {
            var p = SliderPoint(0.75f);
            var down = At(p, p);
            slider.OnPointerDown(down);
            Assert.AreEqual(0f, slider.value, 0.001f, "nothing yet: it may still turn out to be a scroll");
            slider.OnPointerUp(down);
            Assert.AreEqual(0.75f, slider.value, 0.1f);
        }

        [Test]
        public void AVerticalDragScrollsAndKeepsTheValue()
        {
            var p = SliderPoint(0.5f);
            var down = At(p, p);
            slider.OnPointerDown(down);
            slider.OnInitializePotentialDrag(down);
            float before = scroll.content.anchoredPosition.y;
            var drag = At(p + new Vector2(3, 80), p);
            slider.OnDrag(drag);
            slider.OnDrag(At(p + new Vector2(3, 120), p));
            ((ScrollableSlider)slider).OnEndDrag(drag);
            slider.OnPointerUp(drag);
            Assert.AreEqual(0f, slider.value, 0.001f, "the value did not move");
            Assert.AreNotEqual(before, scroll.content.anchoredPosition.y, "the content scrolled");
        }

        [Test]
        public void AHorizontalDragMovesTheSliderAndDoesNotScroll()
        {
            var p = SliderPoint(0.25f);
            var down = At(p, p);
            slider.OnPointerDown(down);
            slider.OnInitializePotentialDrag(down);
            float before = scroll.content.anchoredPosition.y;
            slider.OnDrag(At(SliderPoint(0.9f), p));
            slider.OnPointerUp(At(SliderPoint(0.9f), p));
            Assert.AreEqual(0.9f, slider.value, 0.1f);
            Assert.AreEqual(before, scroll.content.anchoredPosition.y, 0.001f);
        }

        [Test]
        public void WithoutAScrollViewItIsAPlainSlider()
        {
            var fresh = Rect("Fresh", root.transform, new Vector2(0, 300), new Vector2(400, 56));
            var freshHandle = Rect("Handle", fresh, Vector2.zero, new Vector2(16, 16));
            var s = fresh.gameObject.AddComponent<ScrollableSlider>();
            s.handleRect = freshHandle; s.minValue = 0; s.maxValue = 1;
            var corners = new Vector3[4];
            fresh.GetWorldCorners(corners);
            var at = new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, 0.5f), (corners[0].y + corners[2].y) / 2);
            s.OnPointerDown(At(at, at));
            Assert.AreEqual(0.5f, s.value, 0.1f, "it sets the value on press, as a Slider does");
        }
    }
}
