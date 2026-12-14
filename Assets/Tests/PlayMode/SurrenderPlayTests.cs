#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // Stop 4c: gear menu -> Surrender -> Yes in the real duel scene, tapped like a finger does: each tap goes through the event system's raycast to whatever is on
    // top at the centre of the control, so a control that is covered, too small or off screen fails here (a plain onClick.Invoke would not notice).
    public class SurrenderPlayTests : LookPlayBase
    {
        // A finger on the centre of the named control: the topmost raycast hit must be the control (or a part of it), and gets the click.
        private static void Tap(string name)
        {
            var target = Find(name);
            Assert.IsNotNull(target, name + " is not on screen");
            var rect = (RectTransform)target.transform;
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera != null ? canvas.worldCamera : Ui.PointerCamera;
            var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            var data = new PointerEventData(EventSystem.current) { position = point };
            EventSystem.current.RaycastAll(data, hits);
            Assert.IsNotEmpty(hits, $"{name}: a tap at {point} hits nothing");
            var top = hits[0].gameObject;
            Assert.IsTrue(top.transform.IsChildOf(target.transform) || top == target,
                $"{name}: a tap at {point} lands on '{top.name}' ({string.Join(" > ", top.GetComponentsInParent<Transform>().Take(4).Select(t => t.name))}), not on the control");
            data.pointerPress = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
            data.pointerPressRaycast = hits[0];
            ExecuteEvents.Execute(data.pointerPress, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(data.pointerPress, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(data.pointerPress, data, ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator OneScreen_GearMenuSurrenderConfirmEndsTheDuel([Values(false, true)] bool compact)
        {
            yield return Boot(compact, -1);
            var engine = Controller.LiveEngine;
            Assert.AreEqual(compact, HudView.Compact);
            Assert.IsFalse(engine.IsOver);

            Tap("GearButton");
            yield return Frames(3);
            Assert.IsNotNull(Find("Menu_Surrender"), "the gear menu opened with a Surrender row");
            Tap("Menu_Surrender");
            yield return Frames(3);
            Assert.IsNotNull(Find("SurrenderConfirm"), "the question is on screen");
            Assert.IsNull(Find("Menu_Surrender"), "the menu closed");
            Tap("SurrenderYes");
            yield return Frames(6);
            Assert.IsTrue(engine.IsOver, "the duel ended");
            Assert.AreEqual(engine.OpposingTeam(engine.TurnOrder[0].Team), engine.Winner, "the player who gave up lost");
        }

        [UnityTest]
        public IEnumerator OneScreen_CancelLeavesTheDuelRunning([Values(false, true)] bool compact)
        {
            yield return Boot(compact, -1);
            Tap("GearButton");
            yield return Frames(3);
            Tap("Menu_Surrender");
            yield return Frames(3);
            Tap("SurrenderCancel");
            yield return Frames(3);
            Assert.IsNull(Find("SurrenderConfirm"));
            Assert.IsFalse(Controller.LiveEngine.IsOver);
        }
    }
}
#endif
