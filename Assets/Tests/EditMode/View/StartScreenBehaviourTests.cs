using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // What the main menu does: the entries and their order, the menu at rest, hover and keys on a desktop, select-then-open on
    // touch, Quit on Windows only, the dev entries, the footer that never shows the friends key, no card art, and the screen it comes back to after a reload for a new shape.
    public class StartScreenBehaviourTests
    {
        private string savedKey, savedUrl;
        private System.Action previousQuit;

        [SetUp]
        public void SetUp()
        {
            savedKey = RelaySettings.Key;
            savedUrl = RelaySettings.Url;
            previousQuit = ModePicker.QuitGame;
            StartScreens.TakeResume();
            StartScreens.TakeResumeRow();
        }

        [TearDown]
        public void TearDown()
        {
            RelaySettings.Key = savedKey;
            RelaySettings.Url = savedUrl;
            ModePicker.QuitGame = previousQuit;
        }

        private static ModePicker Picker(ScreenCoverageTests.Screens s, System.Action<DuelMode> chosen = null, IReadOnlyList<StartRow> rows = null) =>
            new ModePicker(s.Screen, chosen ?? (_ => { }), rows, s.Decks);

        private static int IndexOf(ModePicker p, string id) => p.Rows.ToList().FindIndex(r => r.Id == id);

        private static IEnumerable<string> Texts(Component root) => root.GetComponentsInChildren<TextMeshProUGUI>(true).Select(t => t.text);

        [Test]
        public void TheMenuListsTheEntriesInOrderAndRestsWithNothingSelected()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                var p = Picker(s);
                CollectionAssert.AreEqual(StartRows.For(true, StartRows.CanQuit).Select(r => r.Id).ToArray(), p.Rows.Select(r => r.Id).ToArray());
                Assert.AreEqual(-1, p.Selected, "at rest: no entry selected");
                Assert.AreEqual(-1, p.Hovered);
                Assert.AreEqual(StartRows.Play, p.Rows[0].Id);
            }
        }

        [Test]
        public void EveryEntryShowsItsIconTitleAndDescriptionAtOnce()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                var p = Picker(s);
                var box = s.Named("ModePicker");
                foreach (var row in p.Rows.Where(r => !r.Small))
                {
                    var entry = box.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Entry_" + row.Id);
                    Assert.AreEqual(row.Title, entry.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Title").text);
                    var description = entry.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Description");
                    Assert.AreEqual(row.Description, description.text);
                    Assert.IsTrue(description.gameObject.activeInHierarchy, "always visible");
                    Assert.IsNotNull(entry.GetComponentsInChildren<Image>(true).First(i => i.name == "Icon").sprite, row.Id + " icon");
                }
            }
        }

        [Test]
        public void TheLitEntryHasTheOrangeEdgeAndTheOthersTheLineEdgeAndAHoverOutranksTheSelection()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                var p = Picker(s);
                var box = s.Named("ModePicker");
                Image Part(string entry, string part) => box.GetComponentsInChildren<Image>(true).First(i => i.name == part && i.transform.IsChildOf(box.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Entry_" + entry)));
                Assert.AreEqual(Ui.Theme.line, Part(StartRows.Play, "Row_" + StartRows.Play).color, "at rest every edge is the line colour");
                p.Select(0);
                Assert.AreEqual(Ui.Theme.focus, Part(StartRows.Play, "Row_" + StartRows.Play).color);
                Assert.AreEqual(Ui.Theme.line, Part(StartRows.Decks, "Row_" + StartRows.Decks).color);
                p.Hover(1);
                Assert.AreEqual(Ui.Theme.focus, Part(StartRows.Decks, "Row_" + StartRows.Decks).color, "the hovered entry is lit");
                Assert.AreEqual(Ui.Theme.line, Part(StartRows.Play, "Row_" + StartRows.Play).color, "and the selected one is not");
                var glass = Ui.Theme.GlassFill(false);   // (the entries are glass: a little see-through on a desktop)
                var lit = Color.Lerp(glass, Ui.Theme.focus, 0.14f);
                lit.a = glass.a;
                Assert.AreEqual(lit, Part(StartRows.Decks, "Fill").color, "orange at 14%, as see-through as the glass");
                p.Hover(-1);
                Assert.AreEqual(Ui.Theme.focus, Part(StartRows.Play, "Row_" + StartRows.Play).color, "back to the selection when the pointer leaves");
            }
        }

        [Test]
        public void TheMenuHasNoCardArtAndNothingOfTheDuelScreen()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                Picker(s);
                var box = s.Named("ModePicker");
                Assert.IsEmpty(box.GetComponentsInChildren<CardView>(true), "no card on the menu");
                Assert.IsFalse(box.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite.name.Contains("Card")), "no card picture");
                Assert.IsFalse(box.GetComponentsInChildren<Camera>(true).Any(), "no extra camera");
            }
        }

        [Test]
        public void ThePointerOnlyHoversWhileTheKeysSelectWrapAndEnterOpensAndEscapeDeselects()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                var p = Picker(s);
                p.Hover(2);
                Assert.AreEqual(-1, p.Selected, "a hover previews, it does not select");
                Assert.AreEqual(2, p.Hovered);
                p.Press(StartKey.Down);
                Assert.AreEqual(0, p.Selected, "from rest, Down takes the first entry");
                Assert.AreEqual(-1, p.Hovered, "the keys take the focus from the pointer");
                p.Press(StartKey.Down);
                Assert.AreEqual(1, p.Selected);
                p.Select(0);
                p.Press(StartKey.Up);
                Assert.AreEqual(p.Rows.Count - 1, p.Selected, "wraps up");
                p.Press(StartKey.Down);
                Assert.AreEqual(0, p.Selected, "wraps down");
                p.Select(IndexOf(p, StartRows.Decks));
                p.Press(StartKey.Back);
                Assert.AreEqual(-1, p.Selected, "Escape returns the menu to rest");
                p.Select(IndexOf(p, StartRows.Decks));
                p.Press(StartKey.Confirm);
                Assert.IsTrue(s.Screen.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "DeckBuilder"));
            }
        }

        [Test]
        public void OnADesktopAClickOpensAnEntryAtOnceAndThereIsNoStartButton()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                var p = Picker(s);
                Assert.IsFalse(s.Named("ModePicker").GetComponentsInChildren<Selectable>(true).Any(c => c.name == "StartButton"));
                s.Named("ModePicker").GetComponentsInChildren<Button>(true).First(b => b.name == "Row_" + StartRows.Decks).onClick.Invoke();
                Assert.AreEqual(StartScreen.DeckBuilder, StartScreens.Open);
            }
        }

        [Test]
        public void OnATouchScreenTheFirstTapSelectsTheSecondOpensAndAnotherEntryMovesTheSelection()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                var p = Picker(s);
                var box = s.Named("ModePicker");
                string DescriptionOf(string id) => box.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Entry_" + id).GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Description").text;
                int decks = IndexOf(p, StartRows.Decks), play = IndexOf(p, StartRows.Play);
                box.GetComponentsInChildren<Button>(true).First(b => b.name == "Row_" + StartRows.Decks).onClick.Invoke();
                Assert.AreEqual(decks, p.Selected, "the first tap selects");
                Assert.AreEqual(StartScreen.ModePicker, StartScreens.Open, "and opens nothing");
                Assert.AreEqual(ModePicker.TapAgain, DescriptionOf(StartRows.Decks), "the entry asks for a second tap");
                p.RowClicked(play);
                Assert.AreEqual(play, p.Selected, "a tap on another entry moves the selection");
                Assert.AreNotEqual(ModePicker.TapAgain, DescriptionOf(StartRows.Decks), "the old entry shows its description again");
                p.RowClicked(decks);
                p.RowClicked(decks);
                Assert.AreEqual(StartScreen.DeckBuilder, StartScreens.Open, "the second tap on the selected entry opens it");
            }
        }

        [Test]
        public void OnATouchScreenADevEntryOpensOnTheFirstTapAndBackReturnsToRest()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                DuelMode? started = null;
                var p = new ModePicker(s.Screen, mode => started = mode, StartRows.For(true, true), s.Decks);
                p.Select(IndexOf(p, StartRows.Play));
                p.Press(StartKey.Back);
                Assert.AreEqual(-1, p.Selected, "back and a tap on empty space deselect");
                p.RowClicked(IndexOf(p, StartRows.Lab));
                Assert.AreEqual(DuelMode.Test, started, "a dev entry opens at once");
            }
        }

        [Test]
        public void SettingsOpensThePanelAndEscapeClosesIt()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                var p = Picker(s);
                p.RowClicked(IndexOf(p, StartRows.Settings));
                Assert.IsTrue(p.SettingsOpen);
                Assert.AreEqual(StartScreen.Settings, StartScreens.Open);
                p.Press(StartKey.Back);
                Assert.IsFalse(p.SettingsOpen);
                Assert.AreEqual(StartScreen.ModePicker, StartScreens.Open);
            }
        }

        [Test]
        public void QuitCallsTheQuitHook()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                int quits = 0;
                ModePicker.QuitGame = () => quits++;
                var p = new ModePicker(s.Screen, _ => { }, StartRows.For(false, true), s.Decks);
                p.RowClicked(IndexOf(p, StartRows.Quit));
                Assert.AreEqual(1, quits);
            }
        }

        [Test]
        public void WithoutWindowsThereIsNoQuitEntryAndARelease_StillHasTheCardLab()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                var p = new ModePicker(s.Screen, _ => { }, StartRows.For(false, false), s.Decks);
                Assert.IsFalse(p.Rows.Any(r => r.Id == StartRows.Quit));
                Assert.IsTrue(p.Rows.Any(r => r.Id == StartRows.Lab) && p.Rows.Any(r => r.Id == StartRows.TagLab), "the Card Lab is in every build (Jad, public copy)");
                CollectionAssert.AreEqual(new[] { StartRows.Play, StartRows.Decks, StartRows.Replays, StartRows.Settings, StartRows.Lab, StartRows.TagLab }, p.Rows.Select(r => r.Id).ToArray());
            }
        }

        [Test]
        public void TheDevEntriesSitUnderADevLabelAndStartTheirModes()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                DuelMode? started = null;
                var p = new ModePicker(s.Screen, mode => started = mode, StartRows.For(true, true), s.Decks);
                Assert.IsTrue(s.Named("ModePicker").GetComponentsInChildren<TextMeshProUGUI>(true).Any(t => t.name == "DevLabel" && t.text == "DEV"));
                p.RowClicked(IndexOf(p, StartRows.Lab));
                Assert.AreEqual(DuelMode.Test, started);
            }
        }

        [Test]
        public void PlayOpensTheLobbyAndTheDeckBuilderOpensTheBuilder()
        {
            var rows = StartRows.For(false, true).ToDictionary(r => r.Id);
            Assert.AreEqual(StartRoute.Play, StartRows.RouteOf(rows[StartRows.Play]));
            Assert.AreEqual(StartRoute.Decks, StartRows.RouteOf(rows[StartRows.Decks]));
            Assert.AreEqual(StartRoute.Settings, StartRows.RouteOf(rows[StartRows.Settings]));
            Assert.AreEqual(StartRoute.Quit, StartRows.RouteOf(rows[StartRows.Quit]));
        }

        [Test]
        public void TheFooterShowsWhatIsKnownLocallyAndNeverTheFriendsKey()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                RelaySettings.Key = "SECRET-KEY-12345";
                RelaySettings.Url = "https://relay.example.org/some/path";
                Picker(s);
                string footer = s.Named("ModePicker").GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "FooterText").text;
                StringAssert.Contains("Friends key saved", footer);
                StringAssert.Contains("relay.example.org", footer);
                StringAssert.Contains(" deck", footer);
                StringAssert.Contains("v" + GameInfo.Version, footer);
                StringAssert.Contains("Dev", footer);
                Assert.IsFalse(footer.Contains("SECRET"), "the key never shows");
                Assert.IsFalse(footer.Contains("some/path"), "only the host of the relay");
                Assert.IsFalse(Texts(s.Named("ModePicker")).Any(t => t.Contains("SECRET")), "nowhere on the menu");
            }
        }

        [Test]
        public void TheFooterTextIsMadeFromPlainFacts()
        {
            string with = MenuFooter.Text(12, true, "https://relay.example.org/x", "1.2", false);
            Assert.AreEqual("12 decks   ·   Friends key saved   ·   Relay relay.example.org   ·   v1.2", with);
            string without = MenuFooter.Text(1, false, "", "1.2", true);
            Assert.AreEqual("1 deck   ·   Friends key not set   ·   v1.2   ·   Dev", without);
            Assert.AreEqual("", MenuFooter.HostOf("not a url"));
        }

        [Test]
        public void AReloadForANewShapeComesBackOnTheSameEntry()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                var p = Picker(s);
                p.Select(2);
                StartScreens.RememberForReload();
                Object.DestroyImmediate(s.Named("ModePicker").gameObject);
                var again = Picker(s);
                Assert.AreEqual(2, again.Selected);
            }
        }

        [Test]
        public void NothingOnTheMenuRunsPerFrameExceptTheKeyboardOnADesktop()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, true))
            {
                Picker(s);
                var behaviours = s.Named("ModePicker").GetComponentsInChildren<MonoBehaviour>(true)
                    .Where(b => b.GetType().GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public) != null)
                    .Select(b => b.GetType().Name).ToList();
                CollectionAssert.IsEmpty(behaviours, "a phone menu has no Update at all (a message adds a timer that removes itself)");
            }
        }
    }
}
