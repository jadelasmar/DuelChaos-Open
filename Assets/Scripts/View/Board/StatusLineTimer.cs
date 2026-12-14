using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DuelChaos.View
{
    // Clears a status line on the start screen: after Seconds, or on the first tap or click. It removes itself, so a screen with no message has no per-frame work.
    public sealed class StatusLineTimer : MonoBehaviour
    {
        public const float Seconds = 6f;

        public Action Expired;
        private float shownAt;

        public static bool ShouldClear(float shownAt, float now, bool tapped) => tapped || now - shownAt >= Seconds;

        private void OnEnable() => shownAt = Time.unscaledTime;

        private void Update()
        {
            bool tapped = Pointer.current != null && Pointer.current.press.wasPressedThisFrame;
            if (!ShouldClear(shownAt, Time.unscaledTime, tapped)) return;
            Expired?.Invoke();
            Destroy(this);
        }
    }
}
