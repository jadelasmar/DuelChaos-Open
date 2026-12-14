using System.Collections.Generic;

namespace DuelChaos.Engine.Tests
{
    // The effect settings of the Stop 3 cards, keyed by image code. They are the same as in cards.json:
    // Step0CardDataTests (dotnet test only) compares every entry with the file.
    public static class Stop3Cards
    {
        public static readonly Dictionary<string, Step0Cards.Def> All = new Dictionary<string, Step0Cards.Def>
        {
            ["TC073"] = new Step0Cards.Def { Name = "Opal Crane", Kind = CardKind.Trap, Specs = new[] { new EffectSpec { block = "Opal Crane" } } },
            ["TC114"] = new Step0Cards.Def
            {
                Name = "Stone Totem", Kind = CardKind.Spell,
                Specs = new[] { new EffectSpec { block = "Equip", atk = 700, monsterType = "Warrior" }, new EffectSpec { block = "DestroysBattlers", monsterType = "Dragon" } },
            },
        };

        public static Card Make(string code, int level = 4, int attack = 1000, int defense = 1000, string type = null) =>
            Step0Cards.Build(code, All[code], level, attack, defense, type);
    }
}
