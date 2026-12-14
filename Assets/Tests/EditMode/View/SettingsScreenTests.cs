using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The main menu's Settings (a full screen, Stop 3b; a rail of categories since 2026-11-16): its categories and rows, that each row stores and applies its setting, Battery saver with its note, Reset
    // with its confirmation, the About block (and that it never shows the friends key), no duel object on it, and big-enough rows. The settings themselves are in
    // GameSettingsTests.
    public class SettingsScreenTests
    {
        private SettingsGuard guard;

        [SetUp] public void SetUp() { guard = new SettingsGuard(); }
        [TearDown] public void TearDown() { guard.Dispose(); }

        private static SettingsScreen Open(ScreenCoverageTests.Screens s, int decks = 9, System.Action back = null)
        {
            var screen = new SettingsScreen(s.Screen, decks, back ?? (() => { }));
            Tween.CompleteAll(screen.Root);
            var group = screen.Root.GetComponent<CanvasGroup>();
            if (group != null) Tween.CompleteAll(group);
            return screen;
        }

        private static Button Row(SettingsScreen screen, string name) => screen.Root.GetComponentsInChildren<Button>(true).First(b => b.name == name);
        private static void Tap(SettingsScreen screen, string name) => Row(screen, name).onClick.Invoke();
        private static string Value(SettingsScreen screen, string name) => Row(screen, name).transform.Find("Value").GetComponent<TextMeshProUGUI>().text;
        private static IEnumerable<string> Texts(SettingsScreen screen) => screen.Root.GetComponentsInChildren<TextMeshProUGUI>(true).Select(t => t.text);

        // Each category and the rows that stand on its page.
        private static readonly (string category, string[] rows)[] Pages =
        {
            ("Sound", new[] { "Slider_Music", "Slider_Effects", "Slider_Ui", "Set_MuteAll" }),
            ("Display", new[] { "Set_Speed", "Set_ReduceFx" }),
            ("Performance", new[] { "Set_Bloom", "Set_Saver", "Set_FrameRate" }),
            ("Gameplay", new[] { "Set_Ask", "Set_ClearMuted", "Set_Log" }),
            ("Online", new[] { "Set_Online" }),
            ("About", new[] { "About_Version", "About_Build", "About_Relay", "About_Decks", "Set_Reset" }),
        };

        private static Rect In(RectTransform root, RectTransform child)
        {
            var corners = new Vector3[4];
            child.GetWorldCorners(corners);
            var low = root.InverseTransformPoint(corners[0]);
            var high = root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheScreenHasTheSixCategoriesAndEveryRowOfTheBrief(bool compact)
        {
            using (var s = new ScreenCoverageTests.Screens(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact))
            {
                var screen = Open(s);
                var names = screen.Root.GetComponentsInChildren<RectTransform>(true).Select(r => r.name).ToList();
                CollectionAssert.AreEqual(SettingsScreen.Categories, Pages.Select(p => p.category).ToArray());
                foreach (var category in SettingsScreen.Categories) { CollectionAssert.Contains(names, "Cat_" + category); CollectionAssert.Contains(names, "Page_" + category); }
                foreach (var row in new[] { "Slider_Music", "Slider_Effects", "Slider_Ui", "Set_MuteAll", "Set_Speed", "Set_ReduceFx", "Set_Bloom", "Set_Saver", "Set_FrameRate",
                                            "Set_Ask", "Set_ClearMuted", "Set_Log", "Set_Online", "Set_Reset", "SettingsBack", "About_Version", "About_Build", "About_Relay", "About_Decks" })
                    CollectionAssert.Contains(names, row);
                Assert.AreEqual(compact, names.Contains("Set_KeepAwake"), "the keep-awake switch is for a phone");
                Assert.AreEqual(!compact, names.Contains("Set_Fullscreen"), "the window mode is for a desktop");
                foreach (var row in names.Where(n => n.StartsWith("Set_") || n.StartsWith("Slider_") || n.StartsWith("About_")).Where(n => !n.EndsWith("_Label") && !n.EndsWith("_Percent") && !n.EndsWith("_Value")))
                    Assert.AreEqual(1, names.Count(n => n == row), row + " exists once");
                Assert.AreEqual("SETTINGS", screen.Root.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Title").text);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OnlyTheChosenCategoryShowsItsRows(bool compact)
        {
            using (var s = new ScreenCoverageTests.Screens(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact))
            {
                var screen = Open(s);
                for (int chosen = 0; chosen < Pages.Length; chosen++)
                {
                    screen.Select(chosen);
                    for (int page = 0; page < Pages.Length; page++)
                        foreach (var row in Pages[page].rows)
                        {
                            var rect = screen.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == row);
                            Assert.AreEqual(page == chosen, rect.gameObject.activeInHierarchy, $"{row} with {Pages[chosen].category} chosen");
                        }
                    Assert.AreEqual(chosen, screen.SelectedCategory);
                }
            }
        }

        public static IEnumerable<TestCaseData> ShapeCases()
        {
            foreach (var shape in new[] { (1920, 1080), (2400, 1080), (1920, 1200), (1024, 768), (1280, 720) })
                foreach (bool compact in new[] { false, true })
                    yield return new TestCaseData(shape.Item1, shape.Item2, compact).SetName($"{shape.Item1}x{shape.Item2}_{(compact ? "Compact" : "Desktop")}");
        }

        [TestCaseSource(nameof(ShapeCases))]
        public void TheRailStandsLeftOfThePageInsideTheScreenAndEveryCategoryFitsWithoutScrolling(int w, int h, bool compact)
        {
            using (var s = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                var screen = Open(s);
                var scroll = screen.Root.Find("Scroll");
                var viewport = In(screen.Root, scroll.GetComponent<RectTransform>());
                var bounds = screen.Root.rect;
                for (int i = 0; i < SettingsScreen.Categories.Length; i++)
                {
                    var rail = In(screen.Root, screen.Rail(i));
                    Assert.IsTrue(bounds.Contains(rail.min) && bounds.Contains(rail.max), $"rail {i} {rail} inside {bounds}");
                    Assert.LessOrEqual(rail.xMax, viewport.xMin + 0.01f, "the rail is left of the rows");
                    Assert.GreaterOrEqual(rail.height, 64f - 0.01f, "a rail button is a tap target");
                    if (i > 0) Assert.GreaterOrEqual(In(screen.Root, screen.Rail(i - 1)).yMin - rail.yMax, 8f - 0.01f, "8 apart");
                    Assert.LessOrEqual(screen.Page(i).sizeDelta.y, viewport.height + 0.01f, SettingsScreen.Categories[i] + " fits without the scrollbar");
                }
            }
        }

        [Test]
        public void AScreenBuiltAgainOpensOnTheCategoryThatWasOpen()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                Open(s).Select(2);
                Assert.AreEqual(2, Open(s).SelectedCategory);
                Open(s).Select(0);
            }
        }

        [Test]
        public void TheScreenHoldsNoDuelObject()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var screen = Open(s);
                Assert.IsEmpty(screen.Root.GetComponentsInChildren<CardView>(true), "no card");
                Assert.IsEmpty(screen.Root.GetComponentsInChildren<RectTransform>(true).Where(r => r.name.StartsWith("Menu_") || r.name.StartsWith("Zone") || r.name == "Board" || r.name == "Hud"), "no gear-menu row, zone, board or HUD");
            }
        }

        [Test]
        public void ASwitchStoresItsSettingAppliesItAtOnceAndShowsItsValue()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var screen = Open(s);
                Assert.AreEqual("Off", Value(screen, "Set_ReduceFx"));
                Tap(screen, "Set_ReduceFx");
                Assert.IsTrue(ResponseSettings.ReduceFx);
                Assert.AreEqual("On", Value(screen, "Set_ReduceFx"));

                Assert.AreEqual("On", Value(screen, "Set_Ask"));
                Tap(screen, "Set_Ask");
                Assert.IsFalse(ResponseSettings.AskDefault);
                Assert.AreEqual("Off", Value(screen, "Set_Ask"));

                Tap(screen, "Set_MuteAll");
                Assert.IsFalse(GameSettings.Sound);
                Assert.IsFalse(AudioLibrary.Enabled, "muted at once");
                Assert.AreEqual("On", Value(screen, "Set_MuteAll"));
                Tap(screen, "Set_MuteAll");
                Assert.IsTrue(GameSettings.Sound);

                bool log = GameSettings.ShowLog;
                Tap(screen, "Set_Log");
                Assert.AreEqual(!log, GameSettings.ShowLog);
            }
        }

        [Test]
        public void TheCyclesStepThroughTheirChoices()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var screen = Open(s);
                Assert.AreEqual("1x", Value(screen, "Set_Speed"));
                Tap(screen, "Set_Speed"); Assert.AreEqual("2x", Value(screen, "Set_Speed"));
                Tap(screen, "Set_Speed"); Assert.AreEqual("Instant", Value(screen, "Set_Speed"));
                Tap(screen, "Set_Speed"); Assert.AreEqual("0.5x", Value(screen, "Set_Speed"));
                Tap(screen, "Set_Speed"); Assert.AreEqual("1x", Value(screen, "Set_Speed"));

                Assert.AreEqual("60 fps", Value(screen, "Set_FrameRate"));
                Tap(screen, "Set_FrameRate");
                Assert.AreEqual(30, GameSettings.DuelFps);
                Assert.AreEqual("30 fps", Value(screen, "Set_FrameRate"));
                Tap(screen, "Set_FrameRate");
                Assert.AreEqual(60, GameSettings.DuelFps);

                PostFxSettings.SetBloom(true);
                screen.Refresh();
                Assert.AreEqual("On", Value(screen, "Set_Bloom"));
                Tap(screen, "Set_Bloom");
                Assert.IsFalse(PostFxSettings.BloomSetting(false));
                Assert.AreEqual("Off", Value(screen, "Set_Bloom"));

                bool full = GameSettings.Fullscreen;
                Tap(screen, "Set_Fullscreen");
                Assert.AreEqual(!full, GameSettings.Fullscreen);
                StringAssert.Contains(!full ? "Fullscreen" : "Windowed", Value(screen, "Set_Fullscreen"));
            }
        }

        [Test]
        public void OnAPhoneTheKeepAwakeSwitchIsOnByDefaultAndStoresItsChoice()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var screen = Open(s);
                Assert.AreEqual("On", Value(screen, "Set_KeepAwake"), "on, as before");
                Tap(screen, "Set_KeepAwake");
                Assert.IsFalse(GameSettings.KeepAwake);
                Assert.AreEqual("Off", Value(screen, "Set_KeepAwake"));
            }
        }

        [Test]
        public void BatterySaverShowsWhatItChangedAndTheRowsFollowAndOffRestoresThem()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                GameSettings.DuelFps = 60;
                PostFxSettings.SetBloom(true);
                ResponseSettings.ReduceFx = false;
                var screen = Open(s);
                Assert.AreEqual("", screen.SaverNote);

                Tap(screen, "Set_Saver");
                Assert.AreEqual("On", Value(screen, "Set_Saver"));
                StringAssert.Contains("Frame rate 30 (was 60)", screen.SaverNote);
                StringAssert.Contains("Bloom off (was on)", screen.SaverNote);
                StringAssert.Contains("Reduce shake and flashes on (was off)", screen.SaverNote);
                Assert.AreEqual("30 fps", Value(screen, "Set_FrameRate"), "the rows show the new values");
                Assert.AreEqual("Off", Value(screen, "Set_Bloom"));
                Assert.AreEqual("On", Value(screen, "Set_ReduceFx"));

                Tap(screen, "Set_Saver");
                Assert.AreEqual("Off", Value(screen, "Set_Saver"));
                Assert.AreEqual("", screen.SaverNote);
                Assert.AreEqual("60 fps", Value(screen, "Set_FrameRate"), "restored");
                Assert.AreEqual("On", Value(screen, "Set_Bloom"));
                Assert.AreEqual("Off", Value(screen, "Set_ReduceFx"));
            }
        }

        [Test]
        public void ClearMutedPromptsClearsThemAndSaysHowManyThereWere()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var screen = Open(s);
                Assert.AreEqual("None muted", Value(screen, "Set_ClearMuted"));
                ResponseSettings.Mute(new[] { "Dusk Beacon", "Mossy Keeper" });
                screen.Refresh();
                Assert.AreEqual("2 muted", Value(screen, "Set_ClearMuted"));
                Tap(screen, "Set_ClearMuted");
                Assert.AreEqual(0, ResponseSettings.MutedCount);
                Assert.AreEqual("None muted", Value(screen, "Set_ClearMuted"));
            }
        }

        [Test]
        public void TheSlidersSetTheVolumesAndShowThePercent()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var screen = Open(s);
                var music = screen.Root.GetComponentsInChildren<Slider>(true).First(x => x.name == "Slider_Music");
                music.value = 0.25f;
                Assert.AreEqual(0.25f, AudioLibrary.MusicVolume, 0.001f);
                var percent = screen.Root.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Slider_Music_Percent");
                Assert.AreEqual("25%", percent.text);
            }
        }

        [Test]
        public void OnlineSettingsOpensTheOnlineScreenAndNeverShowsTheKey()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                RelaySettings.Key = "SECRET-KEY-12345";
                RelaySettings.Url = "https://relay.example.org/some/path";
                var screen = Open(s);
                Assert.AreEqual("Key saved", Value(screen, "Set_Online"));
                Tap(screen, "Set_Online");
                Assert.IsTrue(s.Screen.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == "OnlineSettingsScreen"), "the relay address and the friends key screen");
                foreach (var text in Texts(screen)) StringAssert.DoesNotContain("SECRET", text, "the key is never printed");
            }
        }

        [Test]
        public void TheAboutBlockHasTheVersionTheBuildTheRelayHostAndTheDeckCountAndNeverTheKey()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                RelaySettings.Key = "SECRET-KEY-12345";
                RelaySettings.Url = "https://relay.example.org/some/path?token=abc";
                var screen = Open(s, decks: 12);
                string Of(string name) => screen.Root.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == name + "_Value").text;
                Assert.AreEqual("v" + GameInfo.Version, Of("About_Version"));
                Assert.AreEqual("12", Of("About_Decks"));
                Assert.AreEqual("relay.example.org", Of("About_Relay"), "the host name only");
                Assert.LessOrEqual(Of("About_Build").Length, 8, "a short build identity");
                foreach (var text in Texts(screen))
                {
                    StringAssert.DoesNotContain("SECRET", text);
                    StringAssert.DoesNotContain("token=abc", text);
                    StringAssert.DoesNotContain("some/path", text);
                }
            }
        }

        [Test]
        public void ResetAsksFirstThenPutsEverySettingBackAndKeepsTheFriendsKey()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                RelaySettings.Key = "keep-me";
                var screen = Open(s);
                AnimationSpeed.Index = 2; GameSettings.DuelFps = 30; ResponseSettings.ReduceFx = true;
                screen.Refresh();

                Tap(screen, "Set_Reset");
                Assert.AreEqual(DeckModal.ClearConfirm, screen.Modal, "a confirmation first");
                Assert.AreEqual(2, AnimationSpeed.Index, "nothing changed yet");
                var cancel = screen.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "ModalCancel");
                cancel.onClick.Invoke();
                Assert.AreEqual(DeckModal.None, screen.Modal);
                Assert.AreEqual(2, AnimationSpeed.Index, "cancel keeps everything");

                Tap(screen, "Set_Reset");
                screen.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "ModalPrimary").onClick.Invoke();
                Assert.AreEqual(DeckModal.None, screen.Modal);
                Assert.AreEqual(0, AnimationSpeed.Index);
                Assert.AreEqual(60, GameSettings.DuelFps);
                Assert.IsFalse(ResponseSettings.ReduceFx);
                Assert.AreEqual("1x", Value(screen, "Set_Speed"), "the rows show the defaults at once");
                Assert.AreEqual("keep-me", RelaySettings.Key);
            }
        }

        [Test]
        public void BackAndEscapeLeaveButAnOpenDialogClosesFirst()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                int left = 0;
                var screen = Open(s, back: () => left++);
                Tap(screen, "Set_Reset");
                screen.Close();
                Assert.AreEqual(0, left, "the first Escape closes the question");
                Assert.AreEqual(DeckModal.None, screen.Modal);
                screen.Close();
                Assert.AreEqual(1, left);
                Tap(screen, "SettingsBack");
                Assert.AreEqual(2, left);
            }
        }

        [Test]
        public void TheMainMenuOpensTheScreenAndEscapeClosesIt()
        {
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var picker = new ModePicker(s.Screen, _ => { }, null, s.Decks);
                picker.OpenSettings();
                Assert.IsTrue(picker.SettingsOpen);
                Assert.IsTrue(s.Screen.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "SettingsScreen"));
                Assert.IsFalse(s.Screen.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "SettingsPanel"), "the small panel is gone");
                picker.Press(StartKey.Back);
                Assert.IsFalse(picker.SettingsOpen);
            }
        }

        // ---- big enough ----

        [TestCase(false, 56f)]
        [TestCase(true, 56f)]
        public void EveryRowIsAtLeastAsTallAsItsTapTarget(bool compact, float minimum)
        {
            using (var s = new ScreenCoverageTests.Screens(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact))
            {
                var screen = Open(s);
                foreach (var button in screen.Root.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Set_")))
                    Assert.GreaterOrEqual(((RectTransform)button.transform).rect.height, minimum - 0.01f, button.name);
                foreach (var slider in screen.Root.GetComponentsInChildren<Slider>(true))
                    Assert.GreaterOrEqual(((RectTransform)slider.transform).rect.height, minimum - 0.01f, slider.name);
            }
        }

        [Test]
        public void APhoneUsesTheSameRowsAsADesktopAndAWiderScreenHasWiderRows()
        {
            float Width(bool compact, int w, int h)
            {
                using (var s = new ScreenCoverageTests.Screens(w, h, false, compact))
                {
                    var page = Open(s).Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Page_Sound");
                    return page.rect.width * page.lossyScale.x / s.Rig.Root.lossyScale.x;   // on the screen (a page may be drawn larger than its units)
                }
            }
            var same = OneLayoutTests.CompactNumbersForADesktop();
            try
            {
                LayoutTuning.Override = same;
                Assert.AreEqual(Width(false, 1920, 1080), Width(true, 1920, 1080), 0.01f, "touch changes no rect (at the same reference)");
            }
            finally { LayoutTuning.Override = null; Object.DestroyImmediate(same); }
            Assert.Greater(Width(true, 2400, 1080), Width(true, 1920, 1080) + 100, "a 20:9 screen is 320 units wider: the rows take most of them");
            // (the binder restyle, 2026-11-22: the rows' panel is capped at settings.contentMaxWidth; a wider desktop centres it with more margin)
            Assert.GreaterOrEqual(Width(false, 2400, 1080), Width(false, 1920, 1080) - 0.5f, "a wider desktop never narrows the rows");
        }

        [Test]
        public void OnAPhoneEveryTextIsAtLeast18AndTheRowTextIs22()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var screen = Open(s);
                foreach (var text in screen.Root.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrEmpty(t.text)))
                    Assert.GreaterOrEqual(text.fontSize, UiTheme.MinTextSize, text.name);
                Assert.AreEqual(22, Row(screen, "Set_Speed").GetComponentInChildren<TextMeshProUGUI>().fontSize);
            }
        }

        [Test]
        public void NoRowLabelOrValueIsWiderThanItsBox()
        {
            foreach (bool compact in new[] { false, true })
                using (var s = new ScreenCoverageTests.Screens(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact))
                {
                    AnimationSpeed.Index = 2;
                    ResponseSettings.ReduceFx = true;
                    PostFxSettings.SetBloom(true);
                    GameSettings.EnableBatterySaver();
                    var screen = Open(s);
                    var wide = new List<string>();
                    foreach (var button in screen.Root.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Set_")))
                        foreach (var text in button.GetComponentsInChildren<TextMeshProUGUI>(true))
                        {
                            float need = text.GetPreferredValues(text.text, 100000, 0).x, have = text.rectTransform.rect.width;
                            if (need > have + 0.5f) wide.Add($"{button.name}/{text.name} '{text.text}' {need:0} > {have:0}");
                        }
                    Assert.IsEmpty(wide, (compact ? "phone: " : "desktop: ") + string.Join(" | ", wide));
                    GameSettings.DisableBatterySaver();
                }
        }
    }
}
