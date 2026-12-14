using System.Collections.Generic;

namespace DuelChaos.Engine.Tests
{
    // The effect settings of the Stop 4 cards, keyed by image code. They are the same as in cards.json:
    // Step0CardDataTests (dotnet test only) compares every entry with the file.
    public static class Stop4Cards
    {
        public static readonly Dictionary<string, Step0Cards.Def> All = new Dictionary<string, Step0Cards.Def>
        {
            ["TC077"] = new Step0Cards.Def { Name = "Gilded Golem", Kind = CardKind.Spell, Specs = new[] { new EffectSpec { block = "GildedGolem" } } },
        };

        // Gilded Golem is a Continuous Spell (the card data says so; CardFactory sets Card.Continuous from it): it stays on the field.
        public static Card Make(string code, int level = 4, int attack = 1000, int defense = 1000, string type = null)
        {
            var card = Step0Cards.Build(code, All[code], level, attack, defense, type);
            card.Continuous = code == "TC077";
            return card;
        }
    }
}
