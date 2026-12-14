#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DuelChaos.View.PlayTests
{
    // The finger and the card viewer of the tap tests (TapInspectPlayTests) and the duel screenshots.
    // Tap to inspect in the real duel scene (a phone layout and a desktop one), with a finger made of touch pointer events. A tap uses the same callbacks
    // as the hover (Clickable.Inspect), so the card viewer shows exactly what a hover shows: the opponent's face-down cards and hand stay hidden.
    public abstract class TapInspectBase : LookPlayBase
    {
        protected static ExtendedPointerEventData Finger(Vector2 at) => new ExtendedPointerEventData(EventSystem.current) { pointerType = UIPointerType.Touch, position = at };

        protected static Transform Viewer => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(t => t.name == "CardViewer");
        protected static string ViewerName => Viewer.Find("Name").GetComponent<TextMeshProUGUI>().text;
        protected static string ViewerText => Viewer.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Description").text;   // (the phone's text lies in a scroll view)
        protected static bool ViewerOpen => Viewer.gameObject.activeInHierarchy && ViewerName != "";   // (the phone's viewer is always there: open = it shows something)

        protected static Clickable HandCard(string container, int index)
        {
            var parent = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).First(t => t.name == container && t.Find("HandCard") != null);
            return parent.GetComponentsInChildren<Clickable>(false).Where(c => c.name == "HandCard").ElementAt(index);
        }

        // A tap as the event system sends it to the object a finger presses: down, up, click.
        protected static void Tap(Clickable target)
        {
            var finger = Finger(new Vector2(300, 300));
            target.OnPointerDown(finger);
            target.OnPointerUp(finger);
            target.OnPointerClick(finger);
        }
    }
}
#endif
