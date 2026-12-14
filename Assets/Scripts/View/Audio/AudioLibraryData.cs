using System;
using UnityEngine;

namespace DuelChaos.View
{
    // The list of sounds: event name -> clip. Built from Assets/Audio/audio_map.csv by DuelChaos > Build Audio Library,
    // and saved in a Resources folder so the game (also a built player) finds it by name.
    public class AudioLibraryData : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string name;      // the event, e.g. "card_draw"
            public AudioClip clip;
            public bool music;       // streamed; false = a short effect

            // Silence trimmed from a short effect without touching the file: play from trimStart to trimEnd (seconds).
            // trimEnd = 0 means "to the end of the clip". Measured by the builder (quiet = under 1% of full volume).
            public float trimStart;
            public float trimEnd;
        }

        public Entry[] entries = new Entry[0];
    }
}
