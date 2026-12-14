using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // A player action that the engine offers to the network (DuelEngine's Intercept hook) must be replayed by every machine of a LAN game: a missing case in DuelSync.Apply
    // is a silent desync ("LAN: unknown command"). This reads both sources and compares the lists.
    public class DuelSyncCoverageTests
    {
        private static string Source(string relative) => File.ReadAllText(Path.Combine(CardFactory.ProjectRoot, relative));

        [Test]
        public void EveryActionTheEngineSendsToTheNetwork_HasACaseInDuelSyncApply()
        {
            var intercepted = Directory.GetFiles(Path.Combine(CardFactory.ProjectRoot, "Assets", "Scripts", "Engine"), "*.cs", SearchOption.AllDirectories)
                .SelectMany(file => Regex.Matches(File.ReadAllText(file), "Intercept\\(\"([A-Za-z]+)\"").Cast<Match>().Select(m => m.Groups[1].Value))
                .Distinct().ToList();
            var handled = Regex.Matches(Source("Assets/Scripts/Engine/DuelCommand.cs"), "case \"([A-Za-z]+)\":").Cast<Match>().Select(m => m.Groups[1].Value).ToList();

            Assert.Greater(intercepted.Count, 10, "the scan must find the actions");
            CollectionAssert.Contains(intercepted, "EquipTributeSummon");
            CollectionAssert.IsSubsetOf(intercepted, handled, "an action with no case in DuelSync.Apply is not replayed on the other machines");
        }
    }
}
