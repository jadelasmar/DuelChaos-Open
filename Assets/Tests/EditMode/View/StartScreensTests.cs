using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // A reload of the scene for a new screen shape reopens the start screen that was open (mode picker or 2v2 setup), not always the mode picker.
    public class StartScreensTests
    {
        private GameObject rootObject;
        private UiTheme previousTheme;
        private StartScreen previousOpen;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            previousOpen = StartScreens.Open;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            Assert.IsNotNull(Ui.Theme, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
            StartScreens.Open = StartScreen.None;
            StartScreens.TakeResume();   // (nothing left over from another test)
            rootObject = new GameObject("StartScreensTestRoot", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            Ui.Theme = previousTheme;
            StartScreens.Open = previousOpen;
            Object.DestroyImmediate(rootObject);
        }

        private RectTransform Screen => (RectTransform)rootObject.transform;
        private bool Has(string name) => rootObject.GetComponentsInChildren<Transform>(true).Any(t => t.name == name);

        [Test]
        public void TheModePickerMarksItselfAsOpen()
        {
            new ModePicker(Screen, _ => { });
            Assert.AreEqual(StartScreen.ModePicker, StartScreens.Open);
        }

        [Test]
        public void TheScreenRememberedForAReloadComesBackOnce()
        {
            StartScreens.Open = StartScreen.LanMenu;
            StartScreens.RememberForReload();
            Assert.AreEqual(StartScreen.LanMenu, StartScreens.TakeResume());
            Assert.AreEqual(StartScreen.None, StartScreens.TakeResume(), "it is used up");
        }

        [Test]
        public void WithNothingRememberedThereIsNothingToResume()
        {
            StartScreens.Open = StartScreen.LanMenu;   // open, but no reload for a new shape asked to keep it
            Assert.AreEqual(StartScreen.None, StartScreens.TakeResume());
        }

        // ---- nothing stands before the menu ----

        [TestCase(StartScreen.None)]
        [TestCase(StartScreen.ModePicker)]
        public void TheMenuOpensAtOnceWithNoAccount(StartScreen which)
        {
            using (TempDecks.WithStarterDecks())
            {
                StartScreens.Show(which, Screen, _ => { });
                Assert.IsTrue(Has("ModePicker"));
            }
        }
    }
}
