using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // Writes the build identity into the build (Resources/BuildIdentity.bytes, not in git) before every Unity build, from any menu or command line.
    public static class BuildIdentityStep
    {
        public const string AssetPath = "Assets/Resources/BuildIdentity.bytes";

        public static string Write()
        {
            string full = Path.Combine(Application.dataPath, "..", AssetPath);
            string identity = BuildIdentity.Current;
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            if (!File.Exists(full) || File.ReadAllText(full).Trim() != identity)
            {
                File.WriteAllText(full, identity);
                AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetPath;
        }

        public sealed class Hook : IPreprocessBuildWithReport
        {
            public int callbackOrder => 0;
            public void OnPreprocessBuild(BuildReport report) => Write();
        }
    }
}
