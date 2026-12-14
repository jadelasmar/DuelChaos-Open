using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The ONE settings panel (start screen and in-duel gear menu): which rows each context shows, what the rows change, and proof the gear menu has no copy of its own.
    public class SettingsPanelTests
    {
        private int savedSpeed;
        private bool savedBloom, savedReduce;
        private float savedMusic, savedEffects, savedUi;

        [SetUp]
        public void SetUp()
        {
            ResponseSettings.ResetForTests();
            savedSpeed = AnimationSpeed.Index;
            savedBloom = PostFxSettings.BloomSetting(false);
            savedReduce = ResponseSettings.ReduceFx;
            savedMusic = AudioLibrary.MusicVolume; savedEffects = AudioLibrary.EffectsVolume; savedUi = AudioLibrary.UiVolume;
        }

        [TearDown]
        public void TearDown()
        {
            AnimationSpeed.Index = savedSpeed;
            PostFxSettings.SetBloom(savedBloom);
            ResponseSettings.ReduceFx = savedReduce;
            AudioLibrary.MusicVolume = savedMusic; AudioLibrary.EffectsVolume = savedEffects; AudioLibrary.UiVolume = savedUi;
            ResponseSettings.ResetForTests();
        }

        [Test]
        public void TheGearMenuKeepsItsDuelRowsAndHasNoMainMenuRows()
        {
            var rows = SettingsPanel.RowNames();
            foreach (var name in new[] { "Menu_Speed", "Menu_ReduceFx", "Menu_Bloom", "Menu_Log", "Menu_Sound", "Menu_Ask", "Menu_Muted", "Slider_Music", "Slider_Effects", "Slider_Ui", "Menu_Surrender" })
                CollectionAssert.Contains(rows, name);
            foreach (var name in new[] { "Menu_Back", "Menu_Online", "Set_Saver", "Set_FrameRate", "Set_Fullscreen", "Set_KeepAwake", "Set_Reset" })
                CollectionAssert.DoesNotContain(rows, name, "the new settings are on the Settings screen only: the duel menu does not grow");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ThePanelBuildsExactlyItsRowSet(bool compact)
        {
            using (var rig = new HudRig(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact))
            {
                var panel = new SettingsPanel(rig.Root, "TestPanel");
                var built = panel.Root.GetComponentsInChildren<RectTransform>(true).Select(r => r.name).Where(n => (n.StartsWith("Menu_") || n.StartsWith("Slider_")) && !n.EndsWith("_Label")).ToList();
                CollectionAssert.AreEquivalent(SettingsPanel.RowNames(), built);
                Assert.AreEqual(SettingsPanel.Size, panel.Root.rect.size);
                Assert.IsTrue(panel.AskItem != null && panel.MutedItem != null && panel.SurrenderItem != null);
            }
        }

        [Test]
        public void TheSpeedRowCyclesThroughTheFourSpeedsAndNamesThem()
        {
            using (var rig = new HudRig(1920, 1080, false, false))
            {
                AnimationSpeed.Index = 0;
                int changed = 0;
                var panel = new SettingsPanel(rig.Root, "P") { Changed = () => changed++ };
                panel.Refresh();
                StringAssert.Contains("1x", Label(panel.SpeedItem));
                panel.SpeedItem.onClick.Invoke();
                Assert.AreEqual(1, AnimationSpeed.Index);
                StringAssert.Contains("2x", Label(panel.SpeedItem));
                panel.SpeedItem.onClick.Invoke();
                StringAssert.Contains("Instant", Label(panel.SpeedItem));
                panel.SpeedItem.onClick.Invoke();
                StringAssert.Contains("0.5x", Label(panel.SpeedItem));
                panel.SpeedItem.onClick.Invoke();
                Assert.AreEqual(0, AnimationSpeed.Index);
                Assert.AreEqual(4, changed);
            }
        }

        [Test]
        public void ReduceFxAndBloomToggleAndAreSaved()
        {
            using (var rig = new HudRig(1920, 1080, false, false))
            {
                ResponseSettings.ReduceFx = false;
                PostFxSettings.SetBloom(true);
                var panel = new SettingsPanel(rig.Root, "P");
                panel.ReduceFxItem.onClick.Invoke();
                Assert.IsTrue(ResponseSettings.ReduceFx);
                StringAssert.Contains("on", Label(panel.ReduceFxItem));
                panel.BloomItem.onClick.Invoke();
                Assert.IsFalse(PostFxSettings.BloomSetting(false));
                StringAssert.Contains("off", Label(panel.BloomItem));
            }
        }

        [Test]
        public void TheVolumeSlidersSetTheSavedVolumes()
        {
            using (var rig = new HudRig(1920, 1080, false, false))
            {
                var panel = new SettingsPanel(rig.Root, "P");
                panel.MusicSlider.value = 0.25f; panel.EffectsSlider.value = 0.5f; panel.UiSlider.value = 0.75f;
                Assert.AreEqual(0.25f, AudioLibrary.MusicVolume, 0.001f);
                Assert.AreEqual(0.5f, AudioLibrary.EffectsVolume, 0.001f);
                Assert.AreEqual(0.75f, AudioLibrary.UiVolume, 0.001f);
            }
        }

        [Test]
        public void TheDuelPanelAsksAndMutesThroughResponseSettings()
        {
            using (var rig = new HudRig(1920, 1080, false, false))
            {
                var panel = new SettingsPanel(rig.Root, "P");
                Assert.IsTrue(ResponseSettings.AskAlways);
                panel.AskItem.onClick.Invoke();
                Assert.IsFalse(ResponseSettings.AskAlways);
                StringAssert.Contains("off", Label(panel.AskItem));
                ResponseSettings.Mute(new[] { "Dusk Beacon" });
                panel.Refresh();
                StringAssert.Contains("1", Label(panel.MutedItem));
                panel.MutedItem.onClick.Invoke();
                Assert.AreEqual(0, ResponseSettings.MutedCount);
                ResponseSettings.AskAlways = true;
            }
        }

        // ---- no label wraps ----

        // The worst case of every label: the longest speed name, a reduced bloom, many muted cards, asking off.
        private static void WorstLabels()
        {
            AnimationSpeed.Index = 2;
            PostFxSettings.SetBloom(true);
            ResponseSettings.ReduceFx = true;
            ResponseSettings.AskAlways = false;
            ResponseSettings.Mute(Enumerable.Range(0, 12).Select(i => "Card " + i));
        }

        // The texts whose unwrapped width is more than the box they sit in (a wrapped label is two lines in a one-line row).
        private static System.Collections.Generic.List<string> Overflowing(SettingsPanel panel)
        {
            var found = new System.Collections.Generic.List<string>();
            foreach (var text in panel.Root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (string.IsNullOrEmpty(text.text)) continue;
                float need = text.GetPreferredValues(text.text, 100000, 0).x, have = text.rectTransform.rect.width;
                if (need > have + 0.5f) found.Add($"{text.name} '{text.text}' needs {need:0} of {have:0}");
            }
            return found;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoLabelOfThePanelWraps(bool compact)
        {
            using (var rig = new HudRig(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact))
            {
                WorstLabels();
                var panel = new SettingsPanel(rig.Root, "P");
                var wrapped = Overflowing(panel);
                Assert.IsEmpty(wrapped, string.Join(" | ", wrapped));
                Assert.IsTrue(panel.Root.GetComponentsInChildren<TextMeshProUGUI>(true).Any(t => t.text.StartsWith("Reduce shake and flashes")), "the longest settings label is measured");
            }
        }

        // The mutation check: the same measurement on a panel whose rows are cut narrow must find the wrapped labels.
        [Test]
        public void TheWrapTestGoesRedWhenThePanelIsNarrowed()
        {
            using (var rig = new HudRig(1920, 1080, false, false))
            {
                WorstLabels();
                var panel = new SettingsPanel(rig.Root, "P");
                foreach (var button in panel.Root.GetComponentsInChildren<Button>(true)) ((RectTransform)button.transform).sizeDelta = new Vector2(100, 40);
                Assert.IsNotEmpty(Overflowing(panel), "a 100-unit row cannot hold 'Reduce shake and flashes: on'");
            }
        }

        // ---- the gear menu uses the shared panel and has no copy ----

        [Test]
        public void TheGearMenuIsTheDuelSettingsPanel()
        {
            using (var rig = new HudRig(1920, 1080, false, false))
            {
                Assert.IsNotNull(rig.Hud.Settings);
                Assert.AreEqual("Menu", rig.Hud.Settings.Root.name, "the gear menu keeps its name (HudMotionTests)");
            }
        }

        private static string Source(params string[] relative) => string.Join("\n", relative.Select(r => File.ReadAllText(Path.Combine(Application.dataPath, r))));

        [Test]
        public void NoCodeOutsideTheSharedPanelBuildsOrWiresASettingsRow()
        {
            string hud = Source("Scripts/View/Board/HudView.cs"), duel = Source("Scripts/View/Board/DuelController.cs");
            foreach (var gone in new[] { "MenuRow(", "MenuSlider(", "MenuSlot(", "RowY(", "SpeedItem", "ReduceFxItem", "BloomItem", "AskItem", "MutedItem", "\"Menu_" })
            {
                StringAssert.DoesNotContain(gone, hud, "HudView");
                StringAssert.DoesNotContain(gone, duel, "DuelController");
            }
            foreach (var gone in new[] { "SpeedNames", "SpeedDelayFactor", "SpeedKey" }) StringAssert.DoesNotContain(gone, duel, "DuelController");
        }

        [Test]
        public void EveryRowNameIsOwnedByTheSharedPanelFileOnly()
        {
            var owners = Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories)
                                  .Where(f => File.ReadAllText(f).Contains("\"Menu_Speed\"")).Select(Path.GetFileName).ToList();
            CollectionAssert.AreEqual(new[] { "SettingsPanel.cs" }, owners);
        }

        private static string Label(Button button) => button.GetComponentInChildren<TextMeshProUGUI>().text;
    }
}
