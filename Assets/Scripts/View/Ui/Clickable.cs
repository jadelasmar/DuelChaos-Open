using System;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DuelChaos.View
{
    // Turns clicks and hovers on any UI object (card, slot, LP panel) into plain C# callbacks.
    // The object needs a raycast target (an Image) to receive pointer events.
    //
    // Hold to inspect (a finger): a touch has no hover, so for a touch the hover callbacks are the HOLD. Pressing and keeping the finger on the object for HoldSeconds
    // without moving it calls HoverStart and Held (what the hover shows opens); lifting the finger calls HoverEnd and HoldEnd (it closes). The tap that the lift would
    // make is swallowed, so a hold never also does what a tap does. A finger that moves (a scroll, a drag) before the time is up is not a hold. A mouse is unchanged.
    // Nothing runs while nothing is pressed: the one timer starts on a touch press and a held card costs no work per frame.
    //
    // Inspect (the duel screen, 2026-11-15): the phone has a card viewer that is always there, so a touch needs no hold. With Inspect set, a tap shows what the hover
    // shows (HoverStart, Held, then HoverEnd at once, so a raised card does not stay raised) and then does the tap's own action. There is no hold timer.
    public class Clickable : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerMoveHandler
    {
        public const float HoldSeconds = 0.3f;
        public const float MoveLimit = 16f;   // screen pixels a finger may wander and still be holding

        public Action Clicked;
        public Action HoverStart;
        public Action HoverEnd;
        public Action Held, HoldEnd;           // a touch hold began / ended (only these, not the mouse hover)
        public bool Inspect;                   // a touch tap shows the hover's content (see above) instead of a hold
        public Action<Vector2> PointerMoved;   // screen position, while the pointer is over this object
        public Action PressStart, PressEnd;    // the pointer goes down / up on this object (hold buttons such as Peek)

        private Tween timer;
        private PointerEventData press;
        private Vector2 pressedAt;
        private bool holding, swallowClick;

        private static int heldReleaseFrame = -1;

        public bool Holding => holding;

        // True in the frame a hold ended: a Button under the same finger still gets its click, and asks this to ignore it.
        public static bool ClickFollowsHold => heldReleaseFrame == Time.frameCount;

        public static void ForgetHold() => heldReleaseFrame = -1;

        public static bool IsTouch(PointerEventData eventData) => eventData is ExtendedPointerEventData extended && extended.pointerType == UIPointerType.Touch;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (swallowClick) { swallowClick = false; return; }
            if (Inspect && IsTouch(eventData))
            {
                HoverStart?.Invoke();
                Held?.Invoke();
                HoverEnd?.Invoke();
            }
            Clicked?.Invoke();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsTouch(eventData)) HoverStart?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!IsTouch(eventData)) HoverEnd?.Invoke();
        }

        public void OnPointerMove(PointerEventData eventData) => PointerMoved?.Invoke(eventData.position);

        public void OnPointerDown(PointerEventData eventData)
        {
            PressStart?.Invoke();
            swallowClick = false;
            heldReleaseFrame = -1;
            if (!IsTouch(eventData) || Inspect) return;
            press = eventData;
            pressedAt = eventData.position;
            holding = false;
            timer.Stop();
            timer = Tween.Delay(this, HoldSeconds, static self => self.HoldElapsed(), useUnscaledTime: true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            PressEnd?.Invoke();
            timer.Stop();
            press = null;
            if (!holding) return;
            holding = false;
            swallowClick = true;
            heldReleaseFrame = Time.frameCount;
            HoverEnd?.Invoke();
            HoldEnd?.Invoke();
        }

        private void HoldElapsed()
        {
            if (press == null || !isActiveAndEnabled) return;
            bool moved = (press.position - pressedAt).sqrMagnitude > MoveLimit * MoveLimit;
            if (moved || press.dragging) { press = null; return; }   // a scroll or a drag, not a hold
            holding = true;
            HoverStart?.Invoke();
            Held?.Invoke();
        }

        private void OnDisable()
        {
            timer.Stop();
            press = null;
            holding = false;
        }
    }
}
