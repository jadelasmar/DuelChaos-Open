using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DuelChaos.View.Editor
{
    // DuelChaos > Build: one click for a Windows or Android build. Output goes to Builds/<platform>/DuelChaos.exe / DuelChaos_<version>.apk (Builds/ is in .gitignore).
    // The name and the version are GameInfo.Name and GameInfo.Version: the one place to change them. Every build copies them into the player settings; the main menu shows the version too.
    // The package id keeps the code name on purpose: changing it makes Android install a second app with empty data (Docs/project-status.md, "Content and licences").
    //   Dev     = development build + the DEVTOOLS define (DEBUG panel, Board Style tuner, measuring tools).
    //   Release = no development build, no DEVTOOLS: those classes are not even compiled in. The Card Lab is in both.
    // Every build first runs "Build Card Library" (the card data and icons that go inside the game) and sets the platform settings below,
    // so the build does not depend on what was clicked in Project Settings.
    public static class BuildMenu
    {
        private const string Define = "DEVTOOLS";
        private const string PackageName = "com.elbrownstudios.duelchaos";

        [MenuItem("DuelChaos/Build/Windows Dev")] public static void WindowsDev() => Build(BuildTarget.StandaloneWindows64, true);
        [MenuItem("DuelChaos/Build/Windows Release")] public static void WindowsRelease() => Build(BuildTarget.StandaloneWindows64, false);
        [MenuItem("DuelChaos/Build/Android Dev APK")] public static void AndroidDev() => Build(BuildTarget.Android, true);
        [MenuItem("DuelChaos/Build/Android Release APK")] public static void AndroidRelease() => Build(BuildTarget.Android, false);

        // Called from the command line too:  Unity -batchmode -executeMethod DuelChaos.View.Editor.BuildMenu.WindowsRelease -quit
        private static void Build(BuildTarget target, bool dev)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            var named = NamedBuildTarget.FromBuildTargetGroup(group);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                Debug.LogError($"Build: {target} support is not installed for this Unity version. Add it in Unity Hub (Installs > the editor > Add modules).");
                return;
            }
            if (EditorUserBuildSettings.activeBuildTarget != target && !EditorUserBuildSettings.SwitchActiveBuildTarget(group, target))
            {
                Debug.LogError("Build: could not switch the platform to " + target + ".");
                return;
            }

            CardLibraryBuilder.Build();
            ApplySettings(target, named);

            string platform = target == BuildTarget.Android ? "Android" : "Windows";
            string extension = target == BuildTarget.Android ? ".apk" : ".exe";
            string folder = Path.Combine("Builds", platform + (dev ? "_Dev" : ""));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, OutputName(extension));

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                target = target,
                targetGroup = group,
                locationPathName = path,
                options = dev ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = dev ? new[] { Define } : null,   // the Editor itself keeps its normal defines
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
                Debug.Log($"Build OK: {path}  ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:0} s, {(dev ? "dev" : "release")})");
            else
                Debug.LogError($"Build {summary.result}: {summary.totalErrors} errors. See the console above.");
        }

        // The exe has no version in its name: the in-game updater unpacks a new build over the game folder and starts the same exe again, so the exe and its
        // _Data folder must keep their names from one version to the next. The APK keeps the version (a file to hand around).
        public static string OutputName(string extension) => extension == ".exe" ? $"{GameInfo.Name}{extension}" : $"{GameInfo.Name}_{GameInfo.Version}{extension}";

        // The name and version every build carries: the window title and the Android label; the saved data of a Windows build lives under the name.
        public static void ApplyGameInfo()
        {
            PlayerSettings.productName = GameInfo.Name;
            PlayerSettings.bundleVersion = GameInfo.Version;
        }

        // Runs before every Unity build, including File > Build and Build Profiles, so ProjectSettings.asset never has to carry the name.
        public sealed class GameInfoStep : IPreprocessBuildWithReport
        {
            public int callbackOrder => 0;
            public void OnPreprocessBuild(BuildReport report) => ApplyGameInfo();
        }

        // The settings every build uses (a build must not depend on what happens to be clicked in Project Settings).
        private static void ApplySettings(BuildTarget target, NamedBuildTarget named)
        {
            PlayerSettings.SetManagedStrippingLevel(named, ManagedStrippingLevel.Medium);   // link.xml (Assets/link.xml) keeps what JSON and reflection need
            PlayerSettings.SetApplicationIdentifier(named, PackageName);
            ApplyGameInfo();
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;   // landscape only

            if (target == BuildTarget.Android)
            {
                PlayerSettings.SetScriptingBackend(named, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;      // 64-bit phones only (no ARMv7)
                PlayerSettings.Android.forceInternetPermission = true;                       // the LAN lobby needs sockets
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;  // Android 8.0
                PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;   // the newest one the installed SDK has
                PlayerSettings.Android.bundleVersionCode = GameInfo.Build;
                EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
                EditorUserBuildSettings.buildAppBundle = false;                              // a plain APK for sideloading
            }
            else
            {
                // IL2CPP when its Windows module is installed (smaller, faster), otherwise Mono.
                string il2cppModule = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "windowsstandalonesupport", "Variations", "win64_player_nondevelopment_il2cpp");
                PlayerSettings.SetScriptingBackend(named, Directory.Exists(il2cppModule) ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;   // Alt+Enter switches to full screen in a Windows player
                PlayerSettings.resizableWindow = true;
                PlayerSettings.defaultScreenWidth = 1600;
                PlayerSettings.defaultScreenHeight = 900;
            }
        }
    }
}
