using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The LAN lobby's decks (stop 4b): each chair holds the player's deck as card codes on the host. The lobby that goes to the players carries only the
    // deck's name and a valid mark; the codes travel once, in the start message.
    public class LobbyDecksTests
    {
        private static SeatDeck[] Defaults() => CardFactory.PlayableStarterDecks().Select(SeatDeck.From).ToArray();
        private static SeatDeck Custom(string name = "Custom") => new SeatDeck { Id = "lan", Name = name, Main = CardFactory.PlayableStarterDecks()[1].main.ToList(), Extra = new System.Collections.Generic.List<string>() };

        private static LobbyState Full()
        {
            var lobby = new LobbyState();
            for (int i = 0; i < 4; i++) Assert.GreaterOrEqual(lobby.Join(i + 1, "P" + i, Defaults(), false, "dev" + i), 0);
            return lobby;
        }

        [Test]
        public void ADeckTheLobbyHoldsIsACopyNotTheDefaultListItself()
        {
            var defaults = Defaults();
            var lobby = new LobbyState();
            lobby.Join(1, "A", defaults, false, "d");
            lobby.seats[0].deck.Main.Clear();
            Assert.AreEqual(CardFactory.PlayableStarterDecks()[0].main.Count, defaults[0].Main.Count, "the lobby cannot damage the list it was given");
        }

        [Test]
        public void ChangingTheDeckReplacesItAndCancelsReady()
        {
            var lobby = Full();
            lobby.SetReady(2, true);
            lobby.SetDeck(2, Custom("Mine"));
            Assert.AreEqual("Mine", lobby.seats[1].deckName);
            Assert.IsTrue(lobby.seats[1].deckOk);
            Assert.IsFalse(lobby.seats[1].ready, "a changed deck has to be agreed again");
        }

        [Test]
        public void AnotherPlayersChairIsNeverChanged()
        {
            var lobby = Full();
            string before = lobby.seats[0].deckName;
            lobby.SetDeck(99, Custom("Intruder"));
            Assert.AreEqual(before, lobby.seats[0].deckName);
            Assert.IsTrue(lobby.seats.All(s => s.deckName != "Intruder"));
        }

        [Test]
        public void TheHostCannotStartUntilEveryChairHasAPlayableDeck()
        {
            var lobby = Full();
            for (int i = 1; i <= 4; i++) lobby.SetReady(i, true);
            Assert.AreEqual("", lobby.WhyNotStart());
            lobby.seats[2].deckOk = false;
            string why = lobby.WhyNotStart();
            StringAssert.Contains("P2", why);
            StringAssert.Contains("deck", why);
        }

        [Test]
        public void ACompleteLobbyWithAMissingDeckListCannotStartEither()
        {
            var lobby = Full();
            for (int i = 1; i <= 4; i++) lobby.SetReady(i, true);
            lobby.seats[3].deck = null;
            StringAssert.Contains("P3", lobby.WhyNotStart());
        }

        [Test]
        public void MovingToAnotherChairTakesTheDeckAlong()
        {
            var lobby = new LobbyState();
            lobby.Join(1, "Host", Defaults(), false, "h");
            lobby.Join(2, "Ana", Defaults(), false, "a");
            lobby.SetDeck(2, Custom("Mine"));
            Assert.IsTrue(lobby.Move(2, 3));
            Assert.AreEqual("Mine", lobby.seats[3].deckName);
            CollectionAssert.AreEqual(Custom().Main, lobby.seats[3].deck.Main);
            Assert.AreEqual("", lobby.seats[1].deckName);
            Assert.IsNull(lobby.seats[1].deck);
            Assert.IsFalse(lobby.seats[1].deckOk);
        }

        [Test]
        public void ALeavingPlayerLeavesNoDeckBehindForTheNextOneToInherit()
        {
            var lobby = Full();
            lobby.SetDeck(2, Custom("Mine"));
            lobby.Leave(2, false);
            Assert.AreEqual("", lobby.seats[1].deckName);
            Assert.IsNull(lobby.seats[1].deck);
            Assert.IsFalse(lobby.seats[1].deckOk);
            Assert.AreEqual(3, lobby.Count);
            Assert.AreEqual(1, lobby.Join(7, "Newcomer", Defaults(), false, "devNew"), "the freed chair");
            Assert.AreEqual(CardFactory.PlayableStarterDecks()[1].name, lobby.seats[1].deckName, "the newcomer starts with a built-in deck, not with the earlier player's");
            Assert.AreNotEqual("Mine", lobby.seats[1].deckName);
        }

        [Test]
        public void APlayerWhoLeavesAfterTheStartKeepsTheChairAndTheDeckForTheSameName()
        {
            var lobby = Full();
            lobby.SetDeck(2, Custom("Mine"));
            lobby.Leave(2, true);
            Assert.IsTrue(lobby.seats[1].away);
            Assert.AreEqual("Mine", lobby.seats[1].deckName);
        }

        [Test]
        public void ALateJoinerAfterTheStartIsRefusedAndNoDeckChanges()
        {
            var lobby = Full();
            lobby.SetDeck(2, Custom("Mine"));
            Assert.AreEqual(-1, lobby.Join(9, "Late", Defaults(), true, "devLate"));
            Assert.AreEqual("Mine", lobby.seats[1].deckName);
            Assert.AreEqual(4, lobby.Count);
        }

        [Test]
        public void ASameDeviceThatConnectsAgainBeforeTheStartKeepsItsDeckButMustReadyAgain()
        {
            var lobby = Full();
            lobby.SetDeck(2, Custom("Mine"));
            lobby.SetReady(2, true);
            Assert.AreEqual(1, lobby.Join(20, "P1", Defaults(), false, "dev1"));
            Assert.AreEqual("Mine", lobby.seats[1].deckName);
            Assert.IsFalse(lobby.seats[1].ready);
        }

        [Test]
        public void AChairJoinedWithNoDecksHasNoDeckAndBlocksTheStart()
        {
            var lobby = new LobbyState();
            Assert.AreEqual(0, lobby.Join(1, "A", new SeatDeck[0], false, "a"));
            Assert.IsFalse(lobby.seats[0].deckOk);
            Assert.AreEqual("", lobby.seats[0].deckName);
        }

        [Test]
        public void TheLobbyThatIsSentHasNamesAndMarksButNoCardCodes()
        {
            var lobby = Full();
            lobby.SetDeck(2, Custom("Mine"));
            string json = JsonUtility.ToJson(lobby);
            StringAssert.Contains("Mine", json);
            foreach (string code in lobby.seats[1].deck.Main.Take(5)) StringAssert.DoesNotContain(code, json);
            var back = JsonUtility.FromJson<LobbyState>(json);
            Assert.AreEqual("Mine", back.seats[1].deckName);
            Assert.IsTrue(back.seats[1].deckOk);
            Assert.AreEqual(lobby.seats[1].deckInfo, back.seats[1].deckInfo);
        }

        // ---- unparked (Part 3) ----
        [Test]
        public void AJoinerGetsAPlayableBuiltInDeckAndEachChairAnotherOne()
        {
            var lobby = Full();
            var built = CardFactory.PlayableStarterDecks();
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(lobby.seats[i].deckOk, "chair " + i);
                Assert.AreEqual(built[i % built.Count].name, lobby.seats[i].deckName, "the three starter decks go round the four chairs");
                CollectionAssert.AreEqual(built[i % built.Count].main, lobby.seats[i].deck.Main);
            }
        }
        [Test]
        public void TheDeckInfoLineSaysCardsAndExtraCards()
        {
            var lobby = Full();
            lobby.SetDeck(4, new SeatDeck { Name = "H", Main = CardFactory.PlayableStarterDecks()[0].main.ToList(), Extra = CardFactory.PlayableStarterDecks()[0].extra.ToList() });
            Assert.AreEqual($"{CardFactory.PlayableStarterDecks()[0].main.Count} cards + {CardFactory.PlayableStarterDecks()[0].extra.Count} extra", lobby.seats[3].deckInfo);
            Assert.AreEqual($"{CardFactory.PlayableStarterDecks()[2].main.Count} cards", lobby.seats[2].deckInfo, "Tide has no extra card");
        }

    }
}
