using UnityEngine;

namespace DuelChaos.View
{
    // Remembers how a button looks (Ui.Restyle sets it), so menu sounds can tell a clickable button from a greyed-out one.
    public class ButtonInfo : MonoBehaviour
    {
        public ButtonStyle Style;
        public string ClickSound = AudioEvents.Confirm;   // played when the button is clicked (a Cancel button uses AudioEvents.Cancel; null = silent)
        public bool Clickable => Style != ButtonStyle.Disabled && Style != ButtonStyle.GhostOff;
    }
}
