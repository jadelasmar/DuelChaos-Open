#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using DuelChaos.Engine;
using DuelChaos.Tests.Support;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // The three hidden-information leaks of a LAN game on the real screen, in a real 1280x720 Game view, Desktop and Compact: a LAN machine at the owner's seat reads the
    // names, a LAN machine at the opponent's seat reads neutral lines and sees no toast.
    public class LogLeakPlayTests : LookPlayBase
    {
        private const string Dragon = "Secret Drake", Returned = "Secret Scroll", Shield = "Secret Snare";

        private static string AllText() =>
            string.Join("\n", Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(t => t.text));

        private static bool ToastShows(string text) =>
            Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None).Any(t => t.gameObject.activeInHierarchy && t.text != null && t.text.Contains(text));

        // The full log, open, so the picture shows the lines (Compact has no log strip).
        private IEnumerator Shot(string name)
        {
            var hud = (HudView)typeof(DuelController).GetField("hud", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(Controller);
            hud.SetLogVisible(true);
            hud.SetLogExpanded(true);
            yield return Frames(4);
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            string dir = Path.Combine(Path.GetTempPath(), "duelchaos-logleak");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), texture.EncodeToPNG());
            Object.Destroy(texture);
        }

        // Seat 0 owns the secrets: a face-down Special Summon, a hand card sent back to the Deck, a Set Trap that cannot be used against a lone attacker.
        // The cards are built here with names no starter deck holds, so a name on the screen can only come from these moves.
        private IEnumerator Play(DuelEngine engine)
        {
            var me = engine.TurnOrder[0];
            var foe = engine.TurnOrder[1];
            engine.DebugPlace(new Card(Dragon, 7, 2400, 2000), me, Zone.MonsterZone, Position.FaceDownDefense);
            var back = new Card(Returned, 4, 1000, 1000);
            engine.DebugAddToHand(me, back);
            engine.DebugMove(back, Zone.Deck);
            var shield = HiddenInfoCards.NotReadyTrap(Shield);
            var target = new Card("Lone Guard", 4, 1000, 1000);
            engine.DebugPlace(shield, me, Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(target, me, Zone.MonsterZone);
            var attacker = new Card("Raider", 4, 1500, 1000);
            engine.DebugPlace(attacker, foe, Zone.MonsterZone);
            yield return Frames(10);
            EndTurn(engine);
            engine.DebugSkipToPhase(Phase.Battle);
            engine.Attack(attacker, target);
            Assert.AreEqual(1, engine.Log.OfType<CardNotUsableMessage>().Count(), "the Trap could not be used");
            while (engine.PendingPrompt != null) engine.Pass();
            yield return Frames(40);
        }

        private static void Resolution(bool compact)
        {
            PlayModeWindow.SetCustomRenderingResolution(1280, 720, compact ? "Compact 1280x720" : "Desktop 1280x720");
        }

        [UnityTest]
        public IEnumerator ALanMachineAtTheOwnersSeat_ReadsTheNamesAndTheToast([Values(false, true)] bool compact)
        {
            Resolution(compact);
            yield return Frames(4);
            yield return Boot(compact, 0);
            Assert.AreEqual(1280, Screen.width, "a real 1280x720 Game view");
            Assert.AreEqual(compact, HudView.Compact);
            yield return Play(Controller.LiveEngine);
            string text = AllText();
            StringAssert.Contains(Dragon + " is special summoned", text);
            StringAssert.Contains(Returned + " goes back to", text);
            StringAssert.Contains(Shield + " could not be used", text);
            Assert.IsTrue(ToastShows(Shield + " could not be used"), "the owner's machine shows the toast");
            yield return Shot("owner-" + (compact ? "compact" : "desktop"));
        }

        [UnityTest]
        public IEnumerator ALanMachineAtTheOpponentsSeat_ReadsNeutralLinesAndSeesNoToast([Values(false, true)] bool compact)
        {
            Resolution(compact);
            yield return Frames(4);
            yield return Boot(compact, 1);
            Assert.AreEqual(1280, Screen.width, "a real 1280x720 Game view");
            Assert.AreEqual(compact, HudView.Compact);
            yield return Play(Controller.LiveEngine);
            string text = AllText();
            foreach (string secret in new[] { Dragon, Returned, Shield })
                StringAssert.DoesNotContain(secret, text, "the opponent's screen never shows " + secret);
            StringAssert.Contains("A face-down monster is special summoned", text);
            StringAssert.Contains("A card from the hand goes back to", text);
            Assert.IsFalse(ToastShows("could not be used"), "no toast on the opponent's machine");
            yield return Shot("foe-" + (compact ? "compact" : "desktop"));
        }
    }
}
#endif
