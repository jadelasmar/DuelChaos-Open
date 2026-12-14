using UnityEngine;
using UnityEngine.InputSystem;

namespace DuelChaos.View
{
    // The keys of the deck editor. Beside the list keys: Tab moves between the parts of the screen, "/" or Ctrl+F jumps to the search field, "+" and Enter add a
    // card, "-" and Delete remove one copy, Space opens the card viewer.
    public enum PoolKey { Up, Down, PageUp, PageDown, Home, End, Tab, Confirm, Back, FocusSearch, Plus, Minus, Delete, Space, Left, Right, Undo }

    // Reads the keyboard once a frame and hands the key to the screen. The mapping is a pure function so a test can try it without a keyboard.
    public sealed class PoolKeysReader : MonoBehaviour
    {
        public System.Action<PoolKey> Pressed;
        public System.Func<bool> Typing;   // the search field has the focus: letters, "/" and the arrow keys belong to it

        public static PoolKey? Map(bool up = false, bool down = false, bool enter = false, bool escape = false, bool pageUp = false, bool pageDown = false,
                                   bool home = false, bool end = false, bool tab = false, bool slash = false, bool f = false, bool control = false, bool typing = false,
                                   bool plus = false, bool minus = false, bool delete = false, bool space = false, bool left = false, bool right = false, bool z = false)
        {
            if (escape) return PoolKey.Back;
            if (enter) return PoolKey.Confirm;
            if (tab) return PoolKey.Tab;
            if (typing) return null;
            if (slash || (f && control)) return PoolKey.FocusSearch;
            if (z && control) return PoolKey.Undo;
            if (plus) return PoolKey.Plus;
            if (minus) return PoolKey.Minus;
            if (delete) return PoolKey.Delete;
            if (space) return PoolKey.Space;
            if (pageUp) return PoolKey.PageUp;
            if (pageDown) return PoolKey.PageDown;
            if (home) return PoolKey.Home;
            if (end) return PoolKey.End;
            if (up) return PoolKey.Up;
            if (down) return PoolKey.Down;
            if (left) return PoolKey.Left;
            if (right) return PoolKey.Right;
            return null;
        }

        private void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            var key = Map(k.upArrowKey.wasPressedThisFrame, k.downArrowKey.wasPressedThisFrame, k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame,
                          k.escapeKey.wasPressedThisFrame, k.pageUpKey.wasPressedThisFrame, k.pageDownKey.wasPressedThisFrame, k.homeKey.wasPressedThisFrame,
                          k.endKey.wasPressedThisFrame, k.tabKey.wasPressedThisFrame, k.slashKey.wasPressedThisFrame, k.fKey.wasPressedThisFrame,
                          k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed, Typing != null && Typing(),
                          k.numpadPlusKey.wasPressedThisFrame || k.equalsKey.wasPressedThisFrame, k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame,
                          k.deleteKey.wasPressedThisFrame, k.spaceKey.wasPressedThisFrame,
                          k.leftArrowKey.wasPressedThisFrame, k.rightArrowKey.wasPressedThisFrame, k.zKey.wasPressedThisFrame);
            if (key != null) Pressed?.Invoke(key.Value);
        }
    }
}
