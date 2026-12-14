using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DuelChaos.View
{
    // The rules of the post-processing: one soft bloom on the neon edges, nothing else. On by default on a desktop,
    // off on a phone (one more full-screen pass); the gear menu switches it (saved), and "Reduce shake and flashes" turns it off. Post-processing only
    // reaches what a camera draws, so whenever it runs the canvas is drawn by the camera (Screen Space - Camera); a flat phone board without bloom stays
    // Screen Space - Overlay and costs no camera pass.
    public static class PostFxSettings
    {
        public const string Key = "DuelChaos.Bloom";   // PlayerPrefs: 1 on, 0 off; none = the default of the device

        public static bool BloomDefault(bool compact) => !compact;

        public static bool BloomSetting(bool compact)
        {
            int saved = PlayerPrefs.GetInt(Key, -1);
            return saved < 0 ? BloomDefault(compact) : saved == 1;
        }

        public static void SetBloom(bool on) => PlayerPrefs.SetInt(Key, on ? 1 : 0);

        // The raw saved value: 1 on, 0 off, -1 none yet (the default of the device). Battery saver saves and restores it as it is.
        public static int Saved => PlayerPrefs.GetInt(Key, -1);

        public static void SetSaved(int value)
        {
            if (value < 0) PlayerPrefs.DeleteKey(Key); else PlayerPrefs.SetInt(Key, value);
        }

        public static bool BloomActive(bool setting, bool reduceFx, bool effects) => setting && !reduceFx && effects;

        public static bool CanvasNeedsCamera(bool tiltOff, bool bloom) => !tiltOff || bloom;
    }

    // The global volume: made once in code (no asset), bloom only. Soft and cheap: a high threshold so only the neon edges and bright highlights glow,
    // quarter-resolution, no high-quality filtering. The camera's post-processing is switched with it, so "off" costs nothing.
    public sealed class PostFxView
    {
        private readonly Volume volume;

        public PostFxView(Transform parent)
        {
            var go = new GameObject("PostFx");
            go.transform.SetParent(parent, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "BloomProfile";
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.8f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.6f);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            volume.sharedProfile = profile;
            volume.enabled = false;
        }

        public bool On => volume.enabled;

        public void Apply(bool on, Camera camera)
        {
            volume.enabled = on;
            if (camera != null) camera.GetUniversalAdditionalCameraData().renderPostProcessing = on;
        }
    }
}
