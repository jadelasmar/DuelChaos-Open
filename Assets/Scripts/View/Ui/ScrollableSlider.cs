using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // A slider inside a scroll view. A touch on it waits for the drag threshold: a mostly vertical drag scrolls the view, anything else is the slider's
    // (a tap sets the value on release). Without a ScrollRect above it, it is a plain Slider. Event handlers only: nothing runs per frame.
    public sealed class ScrollableSlider : Slider, IEndDragHandler
    {
        private ScrollRect scroll;
        private bool looked, scrolling, pending;

        private ScrollRect Scroll
        {
            get
            {
                if (!looked) { scroll = GetComponentInParent<ScrollRect>(); looked = true; }
                return scroll;
            }
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            if (Scroll == null) { base.OnPointerDown(eventData); return; }
            pending = true;   // the value is set on release (a tap) or when the drag turns out to be the slider's
            scrolling = false;
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            if (Scroll != null && pending && !scrolling) { pending = false; base.OnPointerDown(eventData); }
            pending = false;
            base.OnPointerUp(eventData);
        }

        public override void OnInitializePotentialDrag(PointerEventData eventData)
        {
            if (Scroll == null) { base.OnInitializePotentialDrag(eventData); return; }
            Scroll.OnInitializePotentialDrag(eventData);   // keeps the drag threshold: the slider's own override switches it off
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (Scroll == null) { base.OnDrag(eventData); return; }
            if (scrolling) { Scroll.OnDrag(eventData); return; }
            if (pending)
            {
                Vector2 moved = eventData.position - eventData.pressPosition;
                if (Mathf.Abs(moved.y) > Mathf.Abs(moved.x))
                {
                    scrolling = true;
                    pending = false;
                    Scroll.OnBeginDrag(eventData);
                    Scroll.OnDrag(eventData);
                    return;
                }
                pending = false;
                base.OnPointerDown(eventData);
            }
            base.OnDrag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (scrolling) { scrolling = false; Scroll.OnEndDrag(eventData); }
        }
    }
}
