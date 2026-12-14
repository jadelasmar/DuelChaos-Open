using UnityEngine;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // The pictures a player build can show for a card: the ones in the CardLibrary (the card pool and the built-in decks). The Editor answers the same way (not
    // from the card folder), so the builder looks in the Editor as it will in a build.
    // Full = the 200 x 290 picture, for anything drawn bigger than about 60 units wide (a grid cell, the details). Thumb = the 50 x 72 one, for the tiny uses
    // (the fan of the deck panel): stretching a thumbnail over a card-sized cell made it blurry.
    // A card with no picture shows its art (CardDatabase.GetSharpArt: the plain generated placeholder) cut to the card's shape, as the board and the viewer do.
    public static class CardPictures
    {
        public static Sprite Thumb(CardData data) => Picture(data, "thumb:");

        public static Sprite Full(CardData data) => Picture(data, "image:");

        public static bool Has(CardData data) => Full(data) != null && Thumb(data) != null;

        private static Sprite Picture(CardData data, string kind)
        {
            if (data == null || string.IsNullOrEmpty(data.image_code)) return null;
            var scan = CardLibrary.Sprite(kind + data.image_code.ToLowerInvariant());
            return scan != null ? scan : CardDatabase.GetSharpArt(data, 200f / 290f);
        }
    }
}
