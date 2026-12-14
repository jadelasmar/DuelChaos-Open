using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // Import settings for the sounds under Assets/Audio, applied whenever a clip is imported:
    //   Music  -> Load Type "Streaming" (played from disk, little memory for a 3-minute track)
    //   SFX    -> Load Type "Decompress On Load" (short sounds, ready to play at once), mono
    //   Both   -> Vorbis, quality 50 % (music) / 60 % (effects)
    // To apply it to clips that are already in the project: menu DuelChaos > Reimport Audio.
    public class AudioImportSettings : AssetPostprocessor
    {
        private const string Folder = "Assets/Audio/";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            bool music = assetPath.Contains("/Music/");
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = music ? 0.5f : 0.6f;   // was 1.0: half the size, no audible difference for this material (Jad's OK 2026-10-22)
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !music;            // short effects in mono; the music stays stereo
        }

        [MenuItem("DuelChaos/Reimport Audio")]
        public static void ReimportAll()
        {
            AssetDatabase.ImportAsset("Assets/Audio", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            Debug.Log("DuelChaos: audio reimported with the audio import settings.");
        }
    }
}
