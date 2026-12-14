using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // DuelChaos > Build Card Library: fills Assets/Resources/CardLibrary.asset with everything a player build needs to run a duel:
    // cards.json and the pictures of every card that is in the game (DeckCatalog.Pool). No deck list goes in: a player's decks come from the server.
    // Run it before every build (the build script does it for you). Cards that are not in the game stay out.
    public static class CardLibraryBuilder
    {
        private const string AssetPath = "Assets/Resources/CardLibrary.asset";

        [MenuItem("DuelChaos/Build Card Library")]
        public static void Build()
        {
            var library = AssetDatabase.LoadAssetAtPath<CardLibrary>(AssetPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<CardLibrary>();
                AssetDatabase.CreateAsset(library, AssetPath);
            }
            library.cardsJson = AssetDatabase.LoadAssetAtPath<TextAsset>(CardDatabase.DataPath);
            library.sprites.Clear();

            var codes = new HashSet<string>();
            foreach (var data in DeckCatalog.Pool) codes.Add(data.image_code);   // every card that is in the game (IsInGame), not only the starter decks' cards

            int missing = 0;
            foreach (string code in codes.OrderBy(c => c))
            {
                var data = CardDatabase.Find(code);
                if (data == null) { missing++; continue; }
                string lower = data.image_code.ToLowerInvariant();
                Add(library, "image:" + lower, data.image);
                Add(library, "thumb:" + lower, data.thumbnail);
                Add(library, "art:" + lower, CardDatabase.ArtFolder + lower + ".jpg");
            }
            foreach (string path in Directory.GetFiles("Assets/Cards/Icons", "*.png", SearchOption.AllDirectories))
                Add(library, "icon:" + Path.ChangeExtension(path.Replace('\\', '/').Substring("Assets/Cards/Icons/".Length), null), path.Replace('\\', '/'));
            foreach (string path in Directory.GetFiles(CardDatabase.PlaceholderFolder, "*.png"))
                Add(library, "placeholder:" + Path.GetFileNameWithoutExtension(path), path.Replace('\\', '/'));
            foreach (string path in Directory.GetFiles("Assets/Art/UI/Icons", "*.png"))
                Add(library, "ui:" + Path.GetFileNameWithoutExtension(path), path.Replace('\\', '/'));

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"Card library: {codes.Count} cards ({missing} not found), {library.sprites.Count} pictures.");
        }

        private static void Add(CardLibrary library, string key, string assetPath)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite != null) library.sprites.Add(new CardLibrary.Entry { key = key, sprite = sprite });
        }
    }
}
