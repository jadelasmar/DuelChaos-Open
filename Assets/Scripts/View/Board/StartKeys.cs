using UnityEngine;
using UnityEngine.InputSystem;

namespace DuelChaos.View
{
    // The keys of the start screen: Up / Down move the selection, Enter starts it, Escape backs out of the settings panel.
    public enum StartKey { Up, Down, Confirm, Back }

    // Reads the keyboard once a frame and hands the key to the screen. The mapping is a pure function so a test can try it without a keyboard.
    public sealed class StartScreenKeys : MonoBehaviour
    {
        public System.Action<StartKey> Pressed;

        public static StartKey? Map(bool up, bool down, bool enter, bool escape) =>
            escape ? StartKey.Back : enter ? StartKey.Confirm : up ? StartKey.Up : down ? StartKey.Down : (StartKey?)null;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            var key = Map(keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame,
                          keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame,
                          keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame,
                          keyboard.escapeKey.wasPressedThisFrame);
            if (key != null) Pressed?.Invoke(key.Value);
        }
    }
}
