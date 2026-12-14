using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Saves every setting a Settings test may touch (PlayerPrefs and the caches in front of them) and puts it all back, so no test leaves the machine's settings changed.
    internal sealed class SettingsGuard : System.IDisposable
    {
        private static readonly string[] IntKeys =
        {
            GameSettings.FrameRateKey, GameSettings.FullscreenKey, GameSettings.KeepAwakeKey, GameSettings.SaverKey, GameSettings.SoundKey, GameSettings.LogKey,
            AnimationSpeed.Key, PostFxSettings.Key, "DuelChaos.AskDefault", "DuelChaos.AskToRespond", "DuelChaos.ReduceFx",
        };
        private static readonly string[] FloatKeys = { AudioLibrary.MusicKey, AudioLibrary.EffectsKey, AudioLibrary.UiKey };
        private static readonly string[] StringKeys = { GameSettings.SaverBackupKey, "DuelChaos.RelayKey", "DuelChaos.RelayUrl", "DuelChaos.MutedCards" };

        private readonly Dictionary<string, object> saved = new Dictionary<string, object>();
        private readonly int speed, category;
        private readonly float music, effects, ui;
        private readonly bool enabled, reduce, ask;

        public SettingsGuard()
        {
            foreach (var k in IntKeys) saved[k] = PlayerPrefs.HasKey(k) ? (object)PlayerPrefs.GetInt(k) : null;
            foreach (var k in FloatKeys) saved[k] = PlayerPrefs.HasKey(k) ? (object)PlayerPrefs.GetFloat(k) : null;
            foreach (var k in StringKeys) saved[k] = PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null;
            speed = AnimationSpeed.Index;
            category = SettingsScreen.RememberedCategory;
            SettingsScreen.RememberCategoryForTests(0);
            music = AudioLibrary.MusicVolume; effects = AudioLibrary.EffectsVolume; ui = AudioLibrary.UiVolume;
            enabled = AudioLibrary.Enabled;
            reduce = ResponseSettings.ReduceFx; ask = ResponseSettings.AskDefault;
            ResponseSettings.ResetForTests();   // (in memory only: a test never writes the muted cards or the ask switch)
            foreach (var k in IntKeys) PlayerPrefs.DeleteKey(k);   // every test starts from the defaults
            foreach (var k in FloatKeys) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.DeleteKey(GameSettings.SaverBackupKey);
            AnimationSpeed.Index = 0;
            AudioLibrary.MusicVolume = AudioLibrary.EffectsVolume = AudioLibrary.UiVolume = 1f;
            PlayerPrefs.DeleteKey(AnimationSpeed.Key);
        }

        public void Dispose()
        {
            foreach (var pair in saved)
            {
                if (pair.Value == null) PlayerPrefs.DeleteKey(pair.Key);
                else if (pair.Value is int i) PlayerPrefs.SetInt(pair.Key, i);
                else if (pair.Value is float f) PlayerPrefs.SetFloat(pair.Key, f);
                else PlayerPrefs.SetString(pair.Key, (string)pair.Value);
            }
            AnimationSpeed.Index = speed;
            SettingsScreen.RememberCategoryForTests(category);
            AudioLibrary.MusicVolume = music; AudioLibrary.EffectsVolume = effects; AudioLibrary.UiVolume = ui;
            AudioLibrary.SetEnabled(enabled);
            ResponseSettings.ResetForTests();
            ResponseSettings.ReduceFx = reduce;
            ResponseSettings.AskDefault = ask;
            PowerPolicy.Enter(false);
            ResponseSettings.ResetForTests();
        }
    }

    // The saved settings the Settings screen adds or reads (GameSettings): the default, what is stored, that PowerPolicy follows, Battery saver and its restore, Reset.
    public class GameSettingsTests
    {
        private SettingsGuard guard;

        [SetUp] public void SetUp() => guard = new SettingsGuard();
        [TearDown] public void TearDown() => guard.Dispose();

        [Test]
        public void EveryNewSettingHasItsDefault()
        {
            Assert.AreEqual(60, GameSettings.DuelFps);
            Assert.IsFalse(GameSettings.FrameRateSaved, "a desktop keeps its own frame rate until one is picked");
            Assert.IsTrue(GameSettings.KeepAwake, "the screen stays awake in a duel, as before");
            Assert.IsFalse(GameSettings.BatterySaver);
            Assert.IsTrue(GameSettings.Sound);
            Assert.IsTrue(ResponseSettings.AskDefault);
        }

        [Test]
        public void TheFrameRateIsStoredAs30Or60()
        {
            GameSettings.DuelFps = 30;
            Assert.AreEqual(30, GameSettings.DuelFps);
            Assert.AreEqual(30, PlayerPrefs.GetInt(GameSettings.FrameRateKey));
            Assert.IsTrue(GameSettings.FrameRateSaved);
            GameSettings.DuelFps = 45;
            Assert.AreEqual(60, GameSettings.DuelFps, "anything over 30 is 60");
            GameSettings.DuelFps = 10;
            Assert.AreEqual(30, GameSettings.DuelFps);
        }

        [Test]
        public void KeepAwakeFullscreenSoundAndLogAreStored()
        {
            GameSettings.KeepAwake = false;
            Assert.AreEqual(0, PlayerPrefs.GetInt(GameSettings.KeepAwakeKey));
            Assert.IsFalse(GameSettings.KeepAwake);
            GameSettings.Fullscreen = false;
            Assert.IsFalse(GameSettings.Fullscreen);
            GameSettings.Fullscreen = true;
            Assert.IsTrue(GameSettings.Fullscreen);
            GameSettings.Sound = false;
            Assert.IsFalse(GameSettings.Sound);
            Assert.IsFalse(AudioLibrary.Enabled, "applied at once");
            GameSettings.Sound = true;
            GameSettings.ShowLog = !GameSettings.ShowLog;
            Assert.AreEqual(GameSettings.ShowLog ? 1 : 0, PlayerPrefs.GetInt(GameSettings.LogKey));
        }

        [Test]
        public void PowerPolicyFollowsTheFrameRateAndTheKeepAwakeSetting()
        {
            var duel30 = PowerPolicy.Decide(true, false, 30, true);
            Assert.AreEqual(30, duel30.Fps);
            Assert.IsFalse(PowerPolicy.Decide(true, false, 60, false).KeepAwake, "a duel lets the screen sleep when the player said so");
            Assert.AreEqual(30, PowerPolicy.Decide(false, false, 60, true).Fps, "menus stay at 30");
            Assert.IsTrue(PowerPolicy.Decide(false, true, 60, false).KeepAwake, "an open network session keeps the screen awake in the menu whatever the setting says");

            GameSettings.DuelFps = 30;
            PowerPolicy.Enter(true);
            Assert.AreEqual(30, PowerPolicy.Current.Fps);
            GameSettings.DuelFps = 60;   // (the setter refreshes the policy at once)
            Assert.AreEqual(60, PowerPolicy.Current.Fps);
            GameSettings.KeepAwake = false;
            Assert.IsFalse(PowerPolicy.Current.KeepAwake);
            PowerPolicy.Enter(false);
            Assert.AreEqual(30, PowerPolicy.Current.Fps);
        }

        [Test]
        public void BatterySaverCapsTheFrameRateTurnsBloomOffAndReduceOnThenRestoresWhatWasThere()
        {
            GameSettings.DuelFps = 60;
            PostFxSettings.SetBloom(true);
            ResponseSettings.ReduceFx = false;

            GameSettings.EnableBatterySaver();
            Assert.IsTrue(GameSettings.BatterySaver);
            Assert.AreEqual(30, GameSettings.DuelFps);
            Assert.IsFalse(PostFxSettings.BloomSetting(false));
            Assert.IsTrue(ResponseSettings.ReduceFx);
            string changes = GameSettings.SaverChanges(false);
            StringAssert.Contains("Frame rate 30 (was 60)", changes);
            StringAssert.Contains("Bloom off (was on)", changes);
            StringAssert.Contains("Reduce shake and flashes on (was off)", changes);

            GameSettings.DisableBatterySaver();
            Assert.IsFalse(GameSettings.BatterySaver);
            Assert.AreEqual(60, GameSettings.DuelFps);
            Assert.IsTrue(PostFxSettings.BloomSetting(false));
            Assert.IsFalse(ResponseSettings.ReduceFx);
            Assert.AreEqual("", GameSettings.SaverChanges(false), "nothing to show once it is off");
            Assert.IsFalse(PlayerPrefs.HasKey(GameSettings.SaverBackupKey), "the snapshot is gone");
        }

        [Test]
        public void BatterySaverOnlyListsWhatItReallyChanged()
        {
            GameSettings.DuelFps = 30;
            PostFxSettings.SetBloom(false);
            ResponseSettings.ReduceFx = false;
            GameSettings.EnableBatterySaver();
            string changes = GameSettings.SaverChanges(false);
            StringAssert.DoesNotContain("Frame rate", changes, "it was 30 already");
            StringAssert.DoesNotContain("Bloom", changes, "it was off already");
            StringAssert.Contains("Reduce shake and flashes on (was off)", changes);

            GameSettings.DisableBatterySaver();
            GameSettings.DuelFps = 30;
            ResponseSettings.ReduceFx = true;
            PostFxSettings.SetBloom(false);
            GameSettings.EnableBatterySaver();
            StringAssert.Contains("already set", GameSettings.SaverChanges(false));
        }

        [Test]
        public void BatterySaverRestoresABloomSettingThatWasNeverSetAsNeverSet()
        {
            PostFxSettings.SetSaved(-1);
            Assert.AreEqual(-1, PostFxSettings.Saved);
            GameSettings.EnableBatterySaver();
            Assert.AreEqual(0, PostFxSettings.Saved);
            GameSettings.DisableBatterySaver();
            Assert.AreEqual(-1, PostFxSettings.Saved, "the device default (on for a desktop, off for a phone) is back, not a saved value");
        }

        [Test]
        public void SwitchingBatterySaverOnTwiceKeepsTheFirstSnapshot()
        {
            GameSettings.DuelFps = 60;
            GameSettings.EnableBatterySaver();
            GameSettings.EnableBatterySaver();
            GameSettings.DisableBatterySaver();
            Assert.AreEqual(60, GameSettings.DuelFps, "the second Enable did not save the already-reduced values");
        }

        [Test]
        public void ResetAllPutsEverySettingBackAndNeverTouchesTheFriendsKeyOrTheRelayAddress()
        {
            RelaySettings.Key = "keep-this-key";
            RelaySettings.Url = "https://relay.example.org";
            AnimationSpeed.Index = 2;
            PostFxSettings.SetBloom(false);
            ResponseSettings.ReduceFx = true;
            ResponseSettings.AskDefault = false;
            AudioLibrary.MusicVolume = 0.2f; AudioLibrary.EffectsVolume = 0.3f; AudioLibrary.UiVolume = 0.4f;
            GameSettings.DuelFps = 30; GameSettings.KeepAwake = false; GameSettings.Fullscreen = false; GameSettings.Sound = false; GameSettings.ShowLog = !GameSettings.ShowLog;
            GameSettings.EnableBatterySaver();

            GameSettings.ResetAll();

            Assert.AreEqual(0, AnimationSpeed.Index);
            Assert.AreEqual(-1, PostFxSettings.Saved);
            Assert.IsFalse(ResponseSettings.ReduceFx);
            Assert.IsTrue(ResponseSettings.AskDefault);
            Assert.AreEqual(1f, AudioLibrary.MusicVolume); Assert.AreEqual(1f, AudioLibrary.EffectsVolume); Assert.AreEqual(1f, AudioLibrary.UiVolume);
            Assert.AreEqual(60, GameSettings.DuelFps);
            Assert.IsFalse(GameSettings.FrameRateSaved);
            Assert.IsTrue(GameSettings.KeepAwake);
            Assert.IsTrue(GameSettings.Sound);
            Assert.IsFalse(GameSettings.BatterySaver);
            Assert.IsFalse(PlayerPrefs.HasKey(GameSettings.SaverBackupKey));
            Assert.AreEqual("keep-this-key", RelaySettings.Key, "the friends key stays");
            Assert.AreEqual("https://relay.example.org", RelaySettings.Url, "so does the relay address");
        }

        [Test]
        public void AskBeforeRespondingHasASavedDefaultThatAnInDuelSwitchDoesNotChange()
        {
            ResponseSettings.AskDefault = false;
            Assert.IsFalse(ResponseSettings.AskAlways, "the screen shows it at once");
            ResponseSettings.AskDefault = true;
            ResponseSettings.AskAlways = false;   // the gear menu's switch: this duel only
            Assert.IsTrue(ResponseSettings.AskDefault);
        }

        [Test]
        public void EveryKeyResetDeletesIsOneOfTheSettingsOwnKeysAndNoneIsAnImportantOne()
        {
            foreach (var key in GameSettings.OwnKeys)
            {
                StringAssert.DoesNotContain("Relay", key);
                StringAssert.DoesNotContain("Deck", key);
            }
        }
    }
}
