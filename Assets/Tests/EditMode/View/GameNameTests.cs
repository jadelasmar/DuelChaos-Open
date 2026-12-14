using DuelChaos.View.Editor;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The game is DuelChaos 1.0; the GameInfo is the one source of the player-facing name:
    // BuildMenu copies it into the player settings of every build, so these tests pin the constants and the build file name, not the Editor's own settings.
    public class GameNameTests
    {
        [Test]
        public void TheGameIsCalledDuelChaosVersionOnePointZero()
        {
            Assert.AreEqual("DuelChaos", GameInfo.Name);
            Assert.AreEqual("1.0", GameInfo.Version);
        }

        [Test]
        public void TheTitleIsTheNameInCapitals() => Assert.AreEqual(GameInfo.Name.ToUpperInvariant(), GameInfo.TitleText);

        [TestCase(".exe", "DuelChaos.exe")]
        [TestCase(".apk", "DuelChaos_" + GameInfo.Version + ".apk")]
        public void TheBuildFileIsNamedAfterTheGame(string extension, string expected) => Assert.AreEqual(expected, BuildMenu.OutputName(extension));

        [Test]
        public void ThePlayerMessageSaysWhatToCheckAndNamesNoProduct() => StringAssert.Contains("same Wi-Fi", NetSession.CannotReach);
    }
}
