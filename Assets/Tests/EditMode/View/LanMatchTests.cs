using System;
using System.IO;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The start message (stop 4b): the host sends every seat's final card lists, and every machine builds the duel from those lists, never from its own
    // deck store. The cards are numbered by their place in the decks (DuelSync), so the same lists must give the same order everywhere.
    public class LanMatchTests
    {
        private string folder;
        private DeckStore store;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "duelchaos-lan-" + Guid.NewGuid().ToString("N"));
            store = new DeckStore(folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static SeatDeck[] Defaults() => CardFactory.PlayableStarterDecks().Select(SeatDeck.From).ToArray();

        private static LobbyState Lobby()
        {
            var lobby = new LobbyState();
            for (int i = 0; i < 4; i++) lobby.Join(i + 1, "P" + i, Defaults(), false, "dev" + i);
            return lobby;
        }

        private static LobbyState LobbyWithCustomDecks()
        {
            var lobby = Lobby();
            var ground = CardFactory.PlayableStarterDecks()[0];
            var shuffled = ground.main.AsEnumerable().Reverse().ToList();   // a custom deck: the Ground cards in another order
            lobby.SetDeck(2, new SeatDeck { Name = "Custom Ground", Main = shuffled, Extra = new System.Collections.Generic.List<string>() });
            return lobby;
        }

        private static string[] Codes(DuelEngine engine, int chair) => engine.TurnOrder[chair].Deck.Select(c => c.Code).ToArray();

        [Test]
        public void TheHostMakesTheMatchFromTheLobbyAndAClientReadsTheSameListsBack()
        {
            var lobby = LobbyWithCustomDecks();
            Assert.IsTrue(DuelSetup.TryFromLobby(lobby, 77, out var match, out string error), error);
            CollectionAssert.AreEqual(new[] { "P0", "P1", "P2", "P3" }, match.names);
            Assert.AreEqual(77, match.seed);
            Assert.AreEqual(4, match.decks.Length);

            var onTheWire = JsonUtility.FromJson<MatchSetup>(JsonUtility.ToJson(match));
            Assert.IsTrue(DuelSetup.TryFromMatch(onTheWire, out var setup, out error), error);
            for (int i = 0; i < 4; i++)
            {
                CollectionAssert.AreEqual(lobby.seats[i].deck.Main, setup.Seats[i].Main, "chair " + i);
                CollectionAssert.AreEqual(lobby.seats[i].deck.Extra, setup.Seats[i].Extra, "chair " + i);
                Assert.AreEqual(lobby.seats[i].deckName, setup.Seats[i].Name);
            }
        }

        [Test]
        public void EveryMachineBuildsTheSameCardsInTheSameOrderFromTheSameStartMessage()
        {
            var lobby = LobbyWithCustomDecks();
            Assert.IsTrue(DuelSetup.TryFromLobby(lobby, 5, out var match, out string error), error);
            Assert.IsTrue(DuelSetup.TryFromMatch(match, out var hostSetup, out error), error);
            Assert.IsTrue(DuelSetup.TryFromMatch(JsonUtility.FromJson<MatchSetup>(JsonUtility.ToJson(match)), out var clientSetup, out error), error);

            var host = DuelBuilder.MakeEngine(DuelMode.Tag, hostSetup, match.seed);
            var client = DuelBuilder.MakeEngine(DuelMode.Tag, clientSetup, match.seed);
            for (int chair = 0; chair < 4; chair++)
            {
                CollectionAssert.AreEqual(Codes(host, chair), Codes(client, chair), "chair " + chair + ": the card numbers of DuelSync are places in this order");
                CollectionAssert.AreEqual(lobby.seats[chair].deck.Main, Codes(client, chair), "the order is the list's order, before the first shuffle");
            }
        }

        [Test]
        public void TheHostRefusesToStartWhenAChairHasNoDeckOrADeckThatBreaksTheRules()
        {
            var lobby = Lobby();
            lobby.seats[2].deck = null;
            Assert.IsFalse(DuelSetup.TryFromLobby(lobby, 1, out var match, out string error));
            Assert.IsNull(match);
            StringAssert.Contains("1B", error);

            lobby = Lobby();
            lobby.seats[1].deck.Main.RemoveRange(0, lobby.seats[1].deck.Main.Count - 39);   // tampered on the host (one card under the minimum, whatever the list): the host checks again
            Assert.IsFalse(DuelSetup.TryFromLobby(lobby, 1, out match, out error));
            StringAssert.Contains("2A", error);
            StringAssert.Contains("minimum is 40", error);
        }

        [Test]
        public void AClientRefusesAStartMessageThatIsBrokenAndNamesTheChair()
        {
            Assert.IsTrue(DuelSetup.TryFromLobby(Lobby(), 1, out var good, out string error), error);
            Assert.IsFalse(DuelSetup.TryFromMatch(null, out _, out error));
            Assert.IsFalse(DuelSetup.TryFromMatch(new MatchSetup(), out _, out error));
            Assert.IsFalse(DuelSetup.TryFromMatch(new MatchSetup { decks = good.decks.Take(3).ToArray(), names = good.names }, out _, out error), "three decks");
            var damaged = new MatchSetup { decks = (string[])good.decks.Clone(), names = good.names, seed = 1 };
            damaged.decks[2] = "garbage";
            Assert.IsFalse(DuelSetup.TryFromMatch(damaged, out _, out error));
            StringAssert.Contains("1B", error);
            var unknown = new MatchSetup { decks = (string[])good.decks.Clone(), names = good.names, seed = 1 };
            unknown.decks[3] = DeckWire.Encode("Fake", Enumerable.Repeat("ZZZ999", 40).ToList(), new System.Collections.Generic.List<string>());
            Assert.IsFalse(DuelSetup.TryFromMatch(unknown, out _, out error));
            StringAssert.Contains("2B", error);
            StringAssert.Contains("ZZZ999", error);
        }

        [Test]
        public void ALanDuelNeverStartsWithoutTheHostsDecksOrWithDecksThatBreakTheRules()
        {
            Assert.IsFalse(DuelBuilder.TryResolve(DuelMode.Tag, null, out var none, out string error), "no deck is built in");
            Assert.IsNull(none);
            Assert.IsNotEmpty(error);
            Assert.IsTrue(DuelSetup.TryFromLobby(Lobby(), 1, out var match, out error), error);
            Assert.IsTrue(DuelSetup.TryFromMatch(match, out var four, out error), error);
            Assert.IsTrue(DuelBuilder.TryResolve(DuelMode.Tag, four, out _, out error), error);
            var tiny = new DuelSetup(Enumerable.Range(0, 4).Select(i => new SeatDeck { Id = "x", Name = "Tiny", Main = CardFactory.PlayableStarterDecks()[0].main.Take(12).ToList() }));
            Assert.IsFalse(DuelBuilder.TryResolve(DuelMode.Tag, tiny, out _, out error));
            StringAssert.Contains("minimum is 40", error);
            var two = new DuelSetup(four.Seats.Take(2));
            Assert.IsFalse(DuelBuilder.TryResolve(DuelMode.Tag, two, out _, out error));
        }

        // ---- unparked (Part 3) ----
        [Test]
        public void AClientWhoseOwnDecksAreGoneOrDifferentStillBuildsTheHostsDecks()
        {
            var lobby = LobbyWithCustomDecks();
            Assert.IsTrue(DuelSetup.TryFromLobby(lobby, 3, out var match, out string error), error);
            var theirs = new SavedDeck { id = DeckStore.NewId(), name = "Custom Ground", main = CardFactory.PlayableStarterDecks()[2].main.ToList() };   // same name, other cards
            Assert.AreEqual("", store.Save(theirs));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "garbage.json"), "{ not a deck");
            foreach (var file in Directory.GetFiles(folder, "*.json").Where(f => !f.EndsWith("garbage.json"))) File.Delete(file);   // and the deck they had is deleted

            Assert.IsTrue(DuelSetup.TryFromMatch(match, out var setup, out error), error);
            var engine = DuelBuilder.MakeEngine(DuelMode.Tag, setup, match.seed);
            CollectionAssert.AreEqual(lobby.seats[1].deck.Main, Codes(engine, 1), "the host's deck for that chair, not the one in this machine's store");
            Assert.IsTrue(DuelBuilder.TryResolve(DuelMode.Tag, setup, out var resolved, out error), error);
            Assert.AreSame(setup, resolved);
        }

    }
}
