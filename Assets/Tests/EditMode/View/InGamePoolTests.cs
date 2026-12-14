using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DuelChaos.Engine;

namespace DuelChaos.View.Tests
{
    // The pool of in-game cards is derived from the card data, never typed in: these tests keep the data, the factory and the plan of the missing cards in step.
    public class InGamePoolTests
    {
        private static List<CardData> NotInGame() =>
            CardDatabase.All.Where(data => !CardFactory.IsInGame(CardFactory.FromData(data))).ToList();

        [Test]
        public void EveryCardWithARealEffectOrNoEffectIsInTheGame_SoNoBuiltCardIsLeftOutByAForgottenListEntry()
        {
            var left = CardDatabase.All.Select(data => (data, card: CardFactory.FromData(data)))
                .Where(pair => (pair.card.EffectStatus == DuelChaos.Engine.EffectStatus.Real || pair.card.EffectStatus == DuelChaos.Engine.EffectStatus.None) && !CardFactory.IsInGame(pair.card))
                .Select(pair => pair.data.name).ToList();
            CollectionAssert.IsEmpty(left);
        }

        [Test]
        public void ThePoolIsExactlyTheCardsThatAreInTheGame()
        {
            Assert.AreEqual(CardDatabase.All.Count - NotInGame().Count, DeckCatalog.Pool.Count);
        }

        [Test]
        public void EveryCardOfThePoolIsInTheGame()
        {
            CollectionAssert.IsEmpty(NotInGame().Select(data => data.image_code), "every card of cards.json has a built effect or is a Normal monster");
        }
    }
}
