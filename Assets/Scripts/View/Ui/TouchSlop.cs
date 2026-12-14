using UnityEngine;
using UnityEngine.EventSystems;

namespace DuelChaos.View
{
    // How far a finger may move before a touch is a drag. The scene's 10 pixels is under 1 mm on a phone, so a tap with a slightly sliding finger
    // would turn into a drag; a phone gets about 2 mm.
    public static class TouchSlop
    {
        public static float Millimetres => LayoutTuning.Current.touch.dragMillimetres;

        public static int Pixels(bool compact, float dpi, int scene) =>
            compact && dpi > 0 ? Mathf.Max(scene, Mathf.RoundToInt(Millimetres / 25.4f * dpi)) : scene;

        // Once per screen that scrolls; the value only changes when the shape or platform does.
        public static void Apply()
        {
            var system = EventSystem.current;
            if (system == null) return;
            system.pixelDragThreshold = Pixels(HudView.Compact, Screen.dpi, system.pixelDragThreshold);
        }
    }
}
