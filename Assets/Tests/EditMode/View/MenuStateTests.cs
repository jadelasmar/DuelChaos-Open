using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The pure parts of the menu state: what the phone's frame rate and screen timeout are in a menu, in a duel and with a network session open, and when the red
    // status line under the logo goes.
    public class MenuStateTests
    {
        [TestCase(false, false, 30, false)]   // a menu: 30 fps, the normal screen timeout
        [TestCase(false, true, 30, true)]     // a menu with a session open (hosting, waiting, the lobby): the screen stays awake
        [TestCase(true, false, 60, true)]     // a duel: 60 fps, never asleep
        [TestCase(true, true, 60, true)]
        public void PowerFollowsTheScreenAndTheSession(bool inDuel, bool session, int fps, bool awake)
        {
            var setting = PowerPolicy.Decide(inDuel, session);
            Assert.AreEqual(fps, setting.Fps);
            Assert.AreEqual(awake, setting.KeepAwake);
        }

        [Test]
        public void AStatusLineGoesOnTheFirstTapOrAfterSixSeconds()
        {
            Assert.IsFalse(StatusLineTimer.ShouldClear(10, 10, false));
            Assert.IsFalse(StatusLineTimer.ShouldClear(10, 15.9f, false));
            Assert.IsTrue(StatusLineTimer.ShouldClear(10, 16, false));
            Assert.IsTrue(StatusLineTimer.ShouldClear(10, 10.1f, true));
        }

        [Test]
        public void TheMessageUnderTheLogoComesBackAsTheTaglineWhenCleared()
        {
            var previousTheme = Ui.Theme;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            var root = new GameObject("MenuStateTestRoot", typeof(RectTransform));
            var previousMessage = NetSession.MenuMessage;
            try
            {
                NetSession.MenuMessage = "The host left the game.";
                var picker = new ModePicker((RectTransform)root.transform, _ => { });
                var tagline = root.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Tagline");
                Assert.IsTrue(picker.MessageShown);
                Assert.AreEqual("The host left the game.", tagline.text);
                Assert.AreEqual(Ui.Theme.danger, tagline.color);
                picker.ClearMessage();
                Assert.IsFalse(picker.MessageShown);
                Assert.AreEqual(ModePicker.DefaultTagline, tagline.text);
                Assert.AreEqual(Ui.Theme.muted, tagline.color);
                picker.ClearMessage();   // (twice is harmless)
                Assert.AreEqual(ModePicker.DefaultTagline, tagline.text);
            }
            finally
            {
                NetSession.MenuMessage = previousMessage;
                Object.DestroyImmediate(root);
                Ui.Theme = previousTheme;
            }
        }

        [Test]
        public void ANormalStartHasNoMessage()
        {
            var previousTheme = Ui.Theme;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            var root = new GameObject("MenuStateTestRoot", typeof(RectTransform));
            var previousMessage = NetSession.MenuMessage;
            try
            {
                NetSession.MenuMessage = null;
                var picker = new ModePicker((RectTransform)root.transform, _ => { });
                Assert.IsFalse(picker.MessageShown);
                Assert.IsNull(root.GetComponentInChildren<StatusLineTimer>(true), "no timer, no per-frame work");
            }
            finally
            {
                NetSession.MenuMessage = previousMessage;
                Object.DestroyImmediate(root);
                Ui.Theme = previousTheme;
            }
        }
    }
}
