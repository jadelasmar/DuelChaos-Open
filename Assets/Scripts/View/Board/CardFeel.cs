using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // "Card feel": a card under the pointer lifts (a little bigger, with a bigger, softer shadow)
    // and, with a mouse, tilts a few degrees towards the pointer. With a finger there is no tilt, only the lift.
    // It moves the card's "Content" child, never the card itself, so the slot's rotation (defense, the opponent's side) and the hand's
    // fixed hit rectangle are not touched. Added to a card the first time it is hovered; it switches itself off once it has settled
    // (no per-frame work for the other cards). Times follow the Animation speed through MotionScale; 0 (Instant) = no motion, only the end state.
    public class CardFeel : MonoBehaviour
    {
        public const float LiftScale = 1.07f;      // the card grows by 7%
        public const float TiltDegrees = 6f;       // at the card's edge
        public const float Seconds = 0.12f;        // at 1x
        public const float ShadowAlpha = 0.7f, ShadowGrow = 30f, ShadowDrop = 26f, Rise = 12f;   // px: the shadow grows around the card and falls down; the card itself rises

        // 1 = normal, 0.5 = twice as fast, 0 = Instant. Set by DuelController from the Animation speed.
        public static float MotionScale = 1;

        private RectTransform content, root;
        private Image shadow;
        private float lift, targetLift;
        private bool scales = true;
        private CardView view;
        private Quaternion tilt = Quaternion.identity, targetTilt = Quaternion.identity;

        public CardFeel Init(RectTransform root, RectTransform content, CardView view)
        {
            this.view = view;
            this.root = root;
            this.content = content;
            enabled = false;
            return this;
        }

        // on = the pointer is over the card. scale false = only the shadow (the hand raises its cards itself).
        public void SetLift(bool on, bool scale = true)
        {
            scales = scale;
            targetLift = on ? 1 : 0;
            if (!on) targetTilt = Quaternion.identity;
            if (on && shadow == null) MakeShadow();
            enabled = true;
            if (MotionScale <= 0) { lift = targetLift; tilt = targetTilt; Apply(); enabled = false; }
        }

        // The pointer moved over the card (screen position). Mouse only: a finger lifts the card but does not tilt it.
        public void Tilt(Vector2 screenPoint)
        {
            if (!CardView.IdleMotion || MotionScale <= 0 || targetLift < 1 || IsTouch) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPoint, Ui.PointerCamera, out var local);
            float nx = Mathf.Clamp(local.x / (root.rect.width / 2), -1f, 1f), ny = Mathf.Clamp(local.y / (root.rect.height / 2), -1f, 1f);
            targetTilt = Quaternion.Euler(-ny * TiltDegrees, nx * TiltDegrees, 0);
            enabled = true;
        }

        private static bool IsTouch => Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed;

        private void MakeShadow()
        {
            shadow = Ui.Image(root, "LiftShadow", Ui.Theme.Scrim(0), FxSprites.Shadow);
            shadow.type = Image.Type.Sliced;
            shadow.raycastTarget = false;
            shadow.transform.SetAsFirstSibling();   // under the card
        }

        // The part of the lift travelled in one frame (1 = the whole way). Instant (0) takes the whole way at once; dividing by it gave NaN or Infinity.
        public static float LiftStep(float deltaTime, float motionScale) => motionScale <= 0 ? 1f : deltaTime / (Seconds * motionScale);

        private void Update()
        {
            float step = LiftStep(Time.unscaledDeltaTime, MotionScale);
            lift = Mathf.MoveTowards(lift, targetLift, step);
            tilt = Quaternion.Slerp(tilt, targetTilt, Mathf.Min(1, step * 2));
            Apply();
            if (lift == targetLift && Quaternion.Angle(tilt, targetTilt) < 0.05f)
            {
                tilt = targetTilt;
                Apply();
                enabled = false;
            }
        }

        // How far the card is raised by the hover right now (CardView.SetState adds it, so a redraw does not cancel it).
        public float RiseNow => scales ? Rise * lift : 0;

        private void Apply()
        {
            content.localScale = Vector3.one * (scales ? Mathf.Lerp(1, LiftScale, lift) : 1);
            content.localRotation = tilt;
            content.anchoredPosition = new Vector2(0, view.StateLift + RiseNow);   // the card rises, so its shadow shows below it
            if (shadow == null) return;
            var rt = shadow.rectTransform;
            rt.Fill(-(ShadowGrow * lift));
            rt.anchoredPosition = Vector2.down * ShadowDrop * lift;
            shadow.color = Ui.Theme.Scrim(ShadowAlpha * lift);
        }
    }
}
