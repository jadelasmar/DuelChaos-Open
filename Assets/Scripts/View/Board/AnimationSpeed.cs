using UnityEngine;

namespace DuelChaos.View
{
    // The "Animation speed" setting (0.5x, 1x, 2x, Instant), saved on this device. One home for it: the start screen and the in-duel gear menu share the
    // settings panel, and the duel reads the speed from here.
    public static class AnimationSpeed
    {
        public const string Key = "DuelChaos.AnimationSpeed";
        // Saved as an index: 0.5x was added after the others, so it sits last in the arrays and first in the cycle (Order); a saved speed keeps its meaning.
        public static readonly string[] Names = { "1x", "2x", "Instant", "0.5x" };
        public static readonly float[] DelayFactor = { 1f, 0.5f, 0f, 2f };   // how long every beat lasts, compared with 1x (the Standby pause, the effects)
        private static readonly float[] LifeRollSpeeds = { 1f, 2f, 1000f, 0.5f };
        private static readonly int[] Order = { 3, 0, 1, 2 };                // the way Next() cycles: 0.5x, 1x, 2x, Instant
        private static int index = -1;

        public static int Index
        {
            get { if (index < 0) index = Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, Names.Length - 1); return index; }
            set { index = Mathf.Clamp(value, 0, Names.Length - 1); PlayerPrefs.SetInt(Key, index); }
        }

        public static string Name => Names[Index];
        public static float Delay => DelayFactor[Index];       // 1, 0.5 or 0
        public static float LifeRoll => LifeRollSpeeds[Index];  // how fast the LP numbers roll
        public static bool IsInstant => DelayFactor[Index] == 0f;

        public static void Next() => Index = Order[(System.Array.IndexOf(Order, Index) + 1) % Order.Length];
    }
}
