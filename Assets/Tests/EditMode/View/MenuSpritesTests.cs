using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The pictures the main menu draws once in code: the Decks icon is a stack of cards.
    public class MenuSpritesTests
    {
        [Test]
        public void TheDecksIconIsAStackOfCardsAFilledFrontCardWithOutlinesBehindIt()
        {
            var icon = MenuSprites.Icon(MenuIcon.Decks).texture;
            int size = icon.width;
            Color At(float x, float y) => icon.GetPixel((int)(x * size), (int)(y * size));
            Assert.Greater(At(0.40f, 0.36f).a, 0.99f, "the front card is filled");
            Assert.Less(At(0.60f, 0.40f).a, 0.5f, "a gap, not a second fill, between the front card and the outline behind it");
            Assert.Greater(At(0.50f, 0.72f).a, 0.5f, "the middle card's top edge is drawn above the front card");
            Assert.Greater(At(0.60f, 0.82f).a, 0.5f, "and the back card's top edge above that");
        }
    }
}
