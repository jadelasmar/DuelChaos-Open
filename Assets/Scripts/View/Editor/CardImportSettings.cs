using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // Every PNG (and the JPG art in Assets/Cards/Art) under Assets/Cards is imported as a plain Sprite: no mipmaps, bilinear filter, max size 512
    // (icons 256), High Quality compression (ASTC on Android, BC7 on Windows: about 8-16 times smaller than uncompressed, Jad's OK 2026-10-22 for the
    // build-size work). The UI art under Assets/Art/UI gets the same (max 1024). Runs by itself whenever such a picture is imported.
    // To apply it to pictures already in the project: menu DuelChaos > Reimport Card Images.
    public class CardImportSettings : AssetPostprocessor
    {
        private const string Folder = "Assets/Cards/", UiFolder = "Assets/Art/UI/";

        private void OnPreprocessTexture()
        {
            bool card = assetPath.StartsWith(Folder), ui = assetPath.StartsWith(UiFolder);
            if (!(card || ui) || !(assetPath.EndsWith(".png") || assetPath.EndsWith(".jpg"))) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.mipmapEnabled = Minified(assetPath);   // only the pictures drawn much smaller than their size: card frames, backs, icons
            importer.mipmapFilter = importer.mipmapEnabled ? TextureImporterMipFilter.KaiserFilter : TextureImporterMipFilter.BoxFilter;   // Kaiser keeps the small levels sharper (the icons are drawn up to 9x smaller than they are)
            importer.maxTextureSize = card ? (assetPath.Contains("/Icons/") ? 256 : 512) : 1024;
            importer.filterMode = FilterMode.Bilinear;
            // Android: ASTC 6x6 (3.6 bits per pixel instead of 8 for the "high quality" default): a card is drawn small on a phone, the difference is not visible.
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = importer.maxTextureSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);
            // Windows: the sharp card art (no transparency) is stored crunched (DXT1): a few times smaller than BC7 at the same look.
            var windows = importer.GetPlatformTextureSettings("Standalone");
            windows.overridden = assetPath.StartsWith(Folder + "Art/");
            windows.maxTextureSize = importer.maxTextureSize;
            windows.format = TextureImporterFormat.DXT1Crunched;
            windows.compressionQuality = 50;
            windows.crunchedCompression = true;
            importer.SetPlatformTextureSettings(windows);
        }

        // Frames and backs are 600 px for a card that is 120 units wide on the board; the 128 / 256 px icons are shown at 14-28 units. Without mip maps
        // such a picture shimmers and aliases. (Everything else is shown at about its own size.)
        private static bool Minified(string path) => path.Contains("/CardFrames/") || path.Contains("/CardBacks/") || path.Contains("/Icons/");

        [MenuItem("DuelChaos/Reimport Card Images")]
        public static void ReimportAll()
        {
            AssetDatabase.ImportAsset("Assets/Cards", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset("Assets/Art/UI", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            Debug.Log("DuelChaos: card images reimported with the card import settings.");
        }
    }
}
