using System;
using System.Collections.Generic;
using UnityEngine;

namespace DuelChaos.View
{
    // The cards that ship INSIDE a player build (Windows / Android). The Editor reads pictures straight from the project folders (AssetDatabase); a built game
    // has none, so DuelChaos > Build Card Library copies cards.json and the pictures (card scan, thumbnail, sharp art, small icons) of every card that is in
    // the game into this one asset. It lives in Assets/Resources/CardLibrary.asset and is loaded once by name. No deck list ships: every deck a player has comes from the server.
    public class CardLibrary : ScriptableObject
    {
        public const string AssetName = "CardLibrary";

        [Serializable] public class Entry { public string key; public Sprite sprite; }

        public TextAsset cardsJson;
        public List<Entry> sprites = new List<Entry>(); // key = "image:" / "thumb:" / "art:" + image code, "icon:" + name, "ui:" + name

        private static CardLibrary instance;
        private static Dictionary<string, Sprite> spriteMap;

        // Loaded once. Null when the library has not been built (the Editor does not need it).
        public static CardLibrary Instance
        {
            get
            {
                if (instance != null) return instance;
                OpenTiming.Mark("beforeLibrary");
                instance = request != null ? request.asset as CardLibrary : Resources.Load<CardLibrary>(AssetName);   // (.asset waits for a load that is still running)
                request = null;
                OpenTiming.Mark("libraryLoad");
                return instance;
            }
        }

        private static ResourceRequest request;

        // A player build: starts reading the library (about 1.1 s on a PC, all card data and pictures) while the player is still looking at the main menu, so
        // opening the deck builder or a duel does not wait for it. Asking for Instance before it is done simply waits for the rest. The Editor has no library.
        public static void Preload()
        {
            if (Application.isEditor || instance != null || request != null) return;
            request = Resources.LoadAsync<CardLibrary>(AssetName);
#if DEVTOOLS || UNITY_EDITOR
            float started = Time.realtimeSinceStartup;
            request.completed += _ => Debug.Log($"CARDLIBRARY preload took {(Time.realtimeSinceStartup - started) * 1000f:0} ms");
#endif
        }

        public static Sprite Sprite(string key)
        {
            var library = Instance;
            if (library == null) return null;
            if (spriteMap == null)
            {
                spriteMap = new Dictionary<string, Sprite>();
                foreach (var entry in library.sprites) spriteMap[entry.key] = entry.sprite;
            }
            return spriteMap.TryGetValue(key, out var sprite) ? sprite : null;
        }
    }
}
