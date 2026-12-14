#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // The real duel scene starts a duel from the decks the deck pick made, and refuses a setup whose decks break the deck rules: the gate in the controller itself
    // (DuelController.BeginDuel), not only in the screens before it.
    public class DuelStartPlayTests
    {
        private const string Scene = "Assets/Scenes/Duel1v1.unity";

        [SetUp]
        public void SetUp()
        {
            DuelController.SeedOverride = 1;
            DuelController.StartMode = DuelMode.Normal;
            DuelController.EffectsEnabled = false;
            DuelController.SkipOpeningDeal = true;
            DuelController.StandbySeconds = 0;
            DuelController.PhaseWindowsEnabled = false;
            DuelController.PendingSetup = null;
            NetSession.MenuMessage = null;
        }

        [TearDown]
        public void TearDown()
        {
            DuelController.SeedOverride = null;
            DuelController.StartMode = null;
            DuelController.EffectsEnabled = true;
            DuelController.SkipOpeningDeal = false;
            DuelController.StandbySeconds = 0.5f;
            DuelController.PhaseWindowsEnabled = true;
            DuelController.PendingSetup = null;
            NetSession.MenuMessage = null;
            account?.Dispose();
            account = null;
        }

        private static IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        private static DuelController Controller => Object.FindFirstObjectByType<DuelController>();

        private TempDecks account;

        [UnityTest]
        public IEnumerator ADuelWithNoDecksNeverStartsBecauseNoDeckIsBuiltIn()
        {
            account = TempDecks.WithStarterDecks();   // (sign-in only: signed out, the start screen is the sign-in and says nothing else)
            yield return Load();
            Assert.IsNull(Controller.LiveEngine, "no engine was made");
            StringAssert.Contains("decks did not arrive", string.Join(" | ", Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None).Select(t => t.text)));
        }

        [UnityTest]
        public IEnumerator ASetupWhoseDeckBreaksTheRulesNeverStartsADuelAndTheStartScreenSaysWhy()
        {
            account = TempDecks.WithStarterDecks();   // (sign-in only: the start screen is behind the sign-in)
            var codes = SmokeDecks.Main();
            DuelController.PendingSetup = new DuelSetup(Enumerable.Range(0, 2).Select(i => new SeatDeck { Id = "x", Name = "Tiny " + i, Main = codes.Take(12).ToList() }));
            yield return Load();
            Assert.IsNull(Controller.LiveEngine, "no engine was made");
            Assert.IsNull(DuelController.PendingSetup, "the refused setup is not kept");
            Assert.IsTrue(Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Any(r => r.name == "ModePicker"), "back on the start screen");
            StringAssert.Contains("minimum is 40", string.Join(" | ", Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None).Select(t => t.text)));
        }

        [UnityTest]
        public IEnumerator TheLabsStartEmptyWithNoDecksFromFiles()
        {
            DuelController.StartMode = DuelMode.TagTest;
            yield return Load();
            var engine = Controller.LiveEngine;
            Assert.IsNotNull(engine, "the 2v2 lab began");
            Assert.AreEqual(4, engine.TurnOrder.Count);
            Assert.IsTrue(engine.TurnOrder.All(seat => seat.Deck.Count == 0 && seat.Hand.Count == 0), "nothing is dealt: the picker adds any card");
        }


        // ---- unparked (Part 3) ----
        [UnityTest]
        public IEnumerator ADuelStartsFromThePickedDecksWithTheExtraCardsInTheFusionDeck()
        {
            account = TempDecks.WithStarterDecks();
            var setup = account.Setup(0, 1);   // Ground (two Fusion cards), Sky
            DuelController.PendingSetup = setup;
            yield return Load();
            var engine = Controller.LiveEngine;
            Assert.IsNotNull(engine, "the duel began");
            Assert.AreSame(setup, DuelController.LastSetup);
            Assert.IsNull(DuelController.PendingSetup, "taken once");
            var first = engine.TurnOrder[0];
            Assert.AreEqual(setup.Seats[0].Main.Count, first.Deck.Count + first.Hand.Count);
            Assert.AreEqual(2, first.ExtraDeck.Count);
            Assert.IsFalse(first.Deck.Concat(first.Hand).Any(c => c.IsFusionMonster));
            Assert.AreEqual(setup.Seats[1].Main.Count, engine.TurnOrder[1].Deck.Count + engine.TurnOrder[1].Hand.Count);
        }
        [UnityTest]
        public IEnumerator TheNextDuelAfterTheEndScreenReloadsTheSceneAndStartsWithTheSameDecksAgain()
        {
            account = TempDecks.WithStarterDecks();
            var setup = account.Setup(1, 2);   // Sky, Tide
            DuelController.PendingSetup = setup;
            yield return Load();
            var first = DuelController.LastSetup;
            Assert.AreSame(setup, first);
            DuelController.PendingSetup = first;   // what the deck pick screen hands over again for the same remembered decks
            yield return Load();
            CollectionAssert.AreEqual(first.Seats.Select(s => s.Id), DuelController.LastSetup.Seats.Select(s => s.Id));
            CollectionAssert.AreEqual(first.Seats[0].Main, DuelController.LastSetup.Seats[0].Main);
        }

    }
}
#endif
