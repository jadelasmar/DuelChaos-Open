using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // DuelChaos > Build Sprite Atlases: packs the small UI pictures (card frames, card backs, UI icons, card icons) into a few atlas textures,
    // so a duel needs far fewer draw calls. Atlases only exist in builds (Sprite Packer mode "build only"): the Editor keeps using the single files.
    // Mip maps are on (the pictures are drawn far below their size) and the padding is 8 px so a low mip level does not mix neighbours.
    // NOT packed on purpose: the card pictures (CardDatabase cuts windows out of sprite.texture, which would then be the whole atlas).
    public static class SpriteAtlasBuilder
    {
        private const string Folder = "Assets/Art/Atlases/";

        private static readonly (string name, string source)[] Atlases =
        {
            ("Atlas_CardFrames", "Assets/Art/UI/CardFrames"),
            ("Atlas_CardBacks", "Assets/Art/UI/CardBacks"),
            ("Atlas_UiIcons", "Assets/Art/UI/Icons"),
            ("Atlas_CardIcons", "Assets/Cards/Icons"),
        };

        [MenuItem("DuelChaos/Build Sprite Atlases")]
        public static void Build()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2Build;   // atlases are packed when a player is built
            if (!AssetDatabase.IsValidFolder("Assets/Art/Atlases")) AssetDatabase.CreateFolder("Assets/Art", "Atlases");
            foreach (var (name, source) in Atlases)
            {
                var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(source);
                if (folder == null) { Debug.LogWarning("Atlas skipped, folder missing: " + source); continue; }
                string path = Folder + name + ".spriteatlasv2";
                var asset = new SpriteAtlasAsset();
                asset.Add(new Object[] { folder });
                SpriteAtlasAsset.Save(asset, path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

                var importer = AssetImporter.GetAtPath(path) as SpriteAtlasImporter;
                if (importer == null) { Debug.LogWarning("Atlas not imported: " + path); continue; }
                importer.includeInBuild = true;
                importer.packingSettings = new SpriteAtlasPackingSettings { enableRotation = false, enableTightPacking = false, padding = 8 };
                importer.textureSettings = new SpriteAtlasTextureSettings { generateMipMaps = true, filterMode = FilterMode.Bilinear, sRGB = true };
                var platform = importer.GetPlatformSettings("DefaultTexturePlatform");
                platform.maxTextureSize = 2048;
                platform.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SetPlatformSettings(platform);
                var android = importer.GetPlatformSettings("Android");
                android.overridden = true;
                android.maxTextureSize = 2048;
                android.format = TextureImporterFormat.ASTC_6x6;   // see CardImportSettings
                importer.SetPlatformSettings(android);
                importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Sprite atlases built in " + Folder + " (packed at build time).");
        }
    }
}
