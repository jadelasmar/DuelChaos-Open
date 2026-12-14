using System;
using System.Collections.Generic;
using DuelChaos.Engine;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DuelChaos.View
{
    // Loads Assets/Cards/Data/cards.json once and finds cards by image_code ("N01") or by name.
    //   var card = CardDatabase.Find("Light Fairy 1");     // or Find("N01")
    //   Sprite picture = CardDatabase.GetSprite(card);
    // Do not print the whole file to look at it: use Find, Count or a script.
    public static class CardDatabase
    {
        public const string DataPath = "Assets/Cards/Data/cards.json";

        private static CardData[] all;
        private static Dictionary<string, CardData> byCode, byName;
        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        public static IReadOnlyList<CardData> All { get { Load(); return all; } }
        public static int Count { get { Load(); return all.Length; } }

        // By image_code first, then by name (both ignore upper / lower case). null if there is no such card.
        public static CardData Find(string codeOrName)
        {
            Load();
            if (string.IsNullOrEmpty(codeOrName)) return null;
            string key = codeOrName.Trim().ToLowerInvariant();
            if (byCode.TryGetValue(key, out var card)) return card;
            return byName.TryGetValue(key, out card) ? card : null;
        }

        // The big picture (200x290) or the thumbnail (50x72), cached after the first load.
        // ponytail: loads through AssetDatabase, so it works in the Editor (Play mode and tests) only.
        // A player build needs the pictures under a Resources folder or in Addressables: add that when we build a player.
        public static Sprite GetSprite(CardData card, bool thumbnail = false)
        {
            if (card == null) return null;
#if UNITY_EDITOR
            string path = thumbnail ? card.thumbnail : card.image;
            if (string.IsNullOrEmpty(path)) return null;   // a card with no picture (the sample cards): the frame shows an empty art window
            if (!sprites.TryGetValue(path, out var sprite) || sprite == null)
                sprites[path] = sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return sprite;
#else
            return CardLibrary.Sprite((thumbnail ? "thumb:" : "image:") + card.image_code.ToLowerInvariant());   // a player build: the picture comes from the CardLibrary
#endif
        }

        // The art of a card (the picture only, no frame or text), cut to the shape of the window it fills: aspect = width / height (centred
        // sideways, a little above centre up and down, so heads stay in); aspect 0 = the whole picture. A card's own art is
        // Assets/Cards/Art/<image code>.jpg; a card without one gets its plain generated placeholder (Placeholder), so it is never null for a card.
        public const string ArtFolder = "Assets/Cards/Art/";
        public const string PlaceholderFolder = "Assets/Cards/Placeholders/";

        public static Sprite GetSharpArt(CardData card, float aspect = 0)
        {
            if (card == null) return null;
            string key = card.image_code + "|" + aspect;
            // A cropped sprite made by Sprite.Create is destroyed when the scene reloads: Unity then reports it as null while the dictionary
            // still holds it, so such an entry is made again (cards lost their picture).
            if (sharpArts.TryGetValue(key, out var cached) && cached != null) return cached;
            var full = OwnArt(card) ?? PlaceholderArt(card);
            var sprite = full == null || aspect <= 0 ? full : Sprite.Create(full.texture, CropTo(full.texture, aspect), new Vector2(0.5f, 0.5f), 100);
            sharpArts[key] = sprite;
            return sprite;
        }

        // Whether the card has a picture of its own (not the placeholder).
        public static bool HasOwnArt(CardData card) => card != null && OwnArt(card) != null;

        // The placeholder's name: the attribute of a monster ("FIRE"), else the category and kind ("SPELL_Quick" for a Quick-Play Spell).
        // Drawn by Tools/make_card_icons.py: the colour of the attribute badge with its glyph, large and faint.
        public static string Placeholder(CardData card)
        {
            var stats = card?.stats;
            if (stats == null) return "SPELL";
            if (stats.category == "Monster") return string.IsNullOrEmpty(stats.attribute) ? "DARK" : stats.attribute.ToUpperInvariant();
            string category = stats.category == "Trap" ? "TRAP" : "SPELL", type = stats.card_type ?? "";
            int open = type.IndexOf('(');
            if (open < 0) return category;
            string kind = type.Substring(open + 1).TrimEnd(')').Split('-')[0].Trim();   // "Spell (Quick-Play)" -> "Quick"
            return category + "_" + kind;
        }

        private static Sprite OwnArt(CardData card) =>
            card.image_code == null ? null : LoadArt("art:" + card.image_code.ToLowerInvariant(), ArtFolder + card.image_code.ToLowerInvariant() + ".jpg");

        private static Sprite PlaceholderArt(CardData card)
        {
            string name = Placeholder(card), category = name.Split('_')[0];
            return LoadArt("placeholder:" + name, PlaceholderFolder + name + ".png") ?? LoadArt("placeholder:" + category, PlaceholderFolder + category + ".png");
        }

        // libraryKey in a player build (the CardLibrary), assetPath in the Editor. Misses are remembered too, so each file is looked for once.
        private static Sprite LoadArt(string libraryKey, string assetPath)
        {
            if (arts.TryGetValue(libraryKey, out var sprite)) return sprite;
#if UNITY_EDITOR
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
#else
            sprite = CardLibrary.Sprite(libraryKey);
#endif
            arts[libraryKey] = sprite;
            return sprite;
        }

        private static readonly Dictionary<string, Sprite> arts = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> sharpArts = new Dictionary<string, Sprite>();

        // Small pictures for the card face, under Assets/Cards/Icons/: "Attributes/LIGHT", "Types/Winged_Beast", "LevelOrb".
        // Cached; null when there is no such file. Editor only, like GetSprite.
        public const string IconFolder = "Assets/Cards/Icons/";

        public static Sprite GetIcon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (icons.TryGetValue(name, out var cached)) return cached;
            Sprite sprite = null;
#if UNITY_EDITOR
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + name + ".png");
#else
            sprite = CardLibrary.Sprite("icon:" + name);
#endif
            icons[name] = sprite;
            return sprite;
        }

        private static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

        // The largest rectangle of the given shape inside the texture. Unity counts y from the bottom.
        private static Rect CropTo(Texture2D texture, float aspect)
        {
            float w = texture.width, h = texture.height;
            if (w / h > aspect)
            {
                float cutW = h * aspect;
                return new Rect((w - cutW) / 2, 0, cutW, h);
            }
            float cutH = w / aspect;
            float fromTop = (h - cutH) * 0.4f;   // keep a little more of the top than of the bottom
            return new Rect(0, h - cutH - fromTop, w, cutH);
        }

        private static void Load()
        {
            if (all != null) return;
            var file = JsonUtility.FromJson<CardFile>(ReadFile());
            all = file.cards ?? Array.Empty<CardData>();
            byCode = new Dictionary<string, CardData>();
            byName = new Dictionary<string, CardData>();
            foreach (var card in all)
            {
                byCode[card.image_code.ToLowerInvariant()] = card;
                string name = card.name.ToLowerInvariant();
                if (!byName.ContainsKey(name)) byName[name] = card;   // two cards with one name: the first wins, use image_code to be exact
            }
        }

        private static string ReadFile()
        {
#if UNITY_EDITOR
            return AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath).text;
#else
            var library = CardLibrary.Instance;
            return library != null && library.cardsJson != null ? library.cardsJson.text : "{}";   // a player build: cards.json inside the CardLibrary
#endif
        }
    }
}
