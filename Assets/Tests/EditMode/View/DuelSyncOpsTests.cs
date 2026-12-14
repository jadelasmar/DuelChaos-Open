using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // LAN lockstep: every action the engine hands to its Intercept hook (a player's action, not an answer to a prompt that the engine derives) must be a command that DuelSync can run on every machine.
    // An action added without its case in DuelSync.Apply would work in hot-seat and be refused over the LAN (Stop 8: the free Special Summon of Ember Lantern).
    public class DuelSyncOpsTests
    {
        [Test]
        public void EveryActionThatTheEngineInterceptsIsRunByDuelSync()
        {
            string engineFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "Scripts/Engine"));
            var intercepted = Directory.GetFiles(engineFolder, "*.cs", SearchOption.AllDirectories)
                .SelectMany(file => Regex.Matches(File.ReadAllText(file), "Intercept\\(\"(\\w+)\"").Cast<Match>().Select(m => m.Groups[1].Value))
                .Distinct().ToList();
            string sync = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "Scripts/Engine/DuelCommand.cs")));
            Assert.Greater(intercepted.Count, 10, "the scan found the engine's actions");
            Assert.Contains("EquipTributeSummon", intercepted);
            var missing = intercepted.Where(op => !sync.Contains("case \"" + op + "\":")).ToList();
            Assert.IsEmpty(missing, "actions with no case in DuelSync.Apply: " + string.Join(", ", missing));
        }
    }
}
