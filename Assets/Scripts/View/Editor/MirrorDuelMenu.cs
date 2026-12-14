using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // Menu DuelChaos > Mirror Duel: starts Play mode in a 1v1 whose screen is drawn from a mirror (the server and a random opponent run in the same process; open
    // Assets/Scenes/Duel1v1.unity first). What it shows is what an online client will: the screen holds no engine and is told only what its seat may see.
    public static class MirrorDuelMenu
    {
        [MenuItem("DuelChaos/Mirror Duel")]
        private static void Open()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Mirror Duel: stop Play mode and use this menu again."); return; }
            PlayerPrefs.SetInt(DuelController.MirrorDuelKey, 1);
            EditorApplication.EnterPlaymode();
        }
    }
}
