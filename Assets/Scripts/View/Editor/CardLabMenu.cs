using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // Menu DuelChaos > Card Lab: starts Play mode straight in the test lab, where the Card Lab is on (open Assets/Scenes/Duel1v1.unity first).
    // In Play mode it only says where the Lab is: the test lab is chosen on the first screen.
    public static class CardLabMenu
    {
        [MenuItem("DuelChaos/Card Lab")]
        private static void Open()
        {
            if (EditorApplication.isPlaying)
            {
                var duel = Object.FindAnyObjectByType<DuelController>();
                if (duel != null && duel.Lab != null && duel.Lab.Active)
                    Debug.Log("Card Lab: it is on. Click an empty zone (or a player's Deck) to add a card.");
                else
                    Debug.LogWarning("Card Lab: it works in the test lab. Stop Play mode and use this menu again, or choose Test lab on the first screen.");
                return;
            }
            PlayerPrefs.SetInt(CardLab.OpenLabKey, 1);
            EditorApplication.EnterPlaymode();
        }
    }
}
