using System;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: DuelChaos.View.Tests.TestSeamsGuard]

namespace DuelChaos.View.Tests
{
    // Domain reload is off, so a static that a test replaced and did not put back outlives the test and breaks a later EditMode or PlayMode run somewhere else.
    // This fails the test that left one, by name. A new seam of the same kind belongs in Leaks().
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
    public sealed class TestSeamsGuardAttribute : Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test;

        public void BeforeTest(ITest test) { }

        public void AfterTest(ITest test)
        {
            string leaks = Leaks();
            if (leaks.Length == 0) return;
            Reset();
            Assert.Fail($"{test.Name} left a test seam set: {leaks}");
        }

        internal static string Leaks()
        {
            var found = new System.Collections.Generic.List<string>();
            if (LanLobbyView.ReloadScene != (Action)LanLobbyView.ReloadActiveScene) found.Add("LanLobbyView.ReloadScene");
            if (ModePicker.QuitGame != (Action)ModePicker.DefaultQuit) found.Add("ModePicker.QuitGame");
            if (ScreenMetrics.CompactOverride != null) found.Add("ScreenMetrics.CompactOverride");
            if (ScreenMetrics.SafeAreaOverride != null) found.Add("ScreenMetrics.SafeAreaOverride");
            if (DuelController.SeedOverride != null) found.Add("DuelController.SeedOverride");
            return string.Join(", ", found);
        }

        private static void Reset()
        {
            LanLobbyView.ReloadScene = LanLobbyView.ReloadActiveScene;
            ModePicker.QuitGame = ModePicker.DefaultQuit;
            ScreenMetrics.CompactOverride = null;
            ScreenMetrics.SafeAreaOverride = null;
            DuelController.SeedOverride = null;
        }
    }

    public class TestSeamsGuardTests
    {
        [Test]
        public void NoSeamIsLeftSetWhenTheRunStarts() => Assert.That(TestSeamsGuardAttribute.Leaks(), Is.Empty);
    }
}
