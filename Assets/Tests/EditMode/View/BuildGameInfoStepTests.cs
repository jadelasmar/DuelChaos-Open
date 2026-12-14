using NUnit.Framework;
using UnityEditor;
using DuelChaos.View.Editor;

namespace DuelChaos.View.Tests
{
    // File > Build and Build Profiles never go through DuelChaos > Build: the preprocess step must put the game's name and version into the player settings.
    public class BuildGameInfoStepTests
    {
        private string name, version, id;

        [SetUp]
        public void SetUp()
        {
            name = PlayerSettings.productName; version = PlayerSettings.bundleVersion;
            id = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone);
        }

        [TearDown]
        public void TearDown() { PlayerSettings.productName = name; PlayerSettings.bundleVersion = version; }

        [Test]
        public void ThePreprocessStepWritesNameAndVersionOverAnOldProjectSettingsValue()
        {
            PlayerSettings.productName = "DuelChaos"; PlayerSettings.bundleVersion = "1.0";
            ((UnityEditor.Build.IPreprocessBuildWithReport)new BuildMenu.GameInfoStep()).OnPreprocessBuild(null);
            Assert.That(PlayerSettings.productName, Is.EqualTo(GameInfo.Name));
            Assert.That(PlayerSettings.bundleVersion, Is.EqualTo(GameInfo.Version));
        }

        [Test]
        public void ThePackageIdIsNotTouched()
        {
            new BuildMenu.GameInfoStep().OnPreprocessBuild(null);
            Assert.That(PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone), Is.EqualTo(id));
            Assert.That(id, Is.EqualTo("com.elbrownstudios.duelchaos"));
        }
    }
}
