using System.Collections.Generic;

namespace DuelChaos.Engine.Tests
{
    // The effect settings of the Stop 2 cards, keyed by image code. They are the same as in cards.json:
    // Step0CardDataTests (dotnet test only) compares every entry with the file.
    public static class Stop2Cards
    {
        public static readonly Dictionary<string, Step0Cards.Def> All = new Dictionary<string, Step0Cards.Def>
        {
            ["TC027"] = new Step0Cards.Def
            {
                Name = "Silver Mantle", Kind = CardKind.Monster,
                Specs = new[] { new EffectSpec { block = "QuickEffect" }, new EffectSpec { block = "NegateSpell", side = "opponent", costTributeSelf = true, onlyFoeTurn = true } },
            },
            ["TC025"] = new Step0Cards.Def
            {
                Name = "Silver Sprite", Kind = CardKind.Monster,
                Specs = new[]
                {
                    new EffectSpec { block = "RemoveFromGraveyards", side = "opponent", count = 2, optional = true, trigger = "damageInflicted", onlySelf = true },
                    new EffectSpec { block = "LastingRule", mode = "noGraveyardBanish" },
                },
            },
            ["TC053"] = new Step0Cards.Def { Name = "Dusk Badger", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "DuskBadger", trigger = "flip" } } },
            ["TC083"] = new Step0Cards.Def { Name = "Silver Keeper", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "SilverKeeper", trigger = "killedInBattle" } } },
            ["TC108"] = new Step0Cards.Def
            {
                Name = "Cinder Sprite", Kind = CardKind.Monster,
                Specs = new[]
                {
                    new EffectSpec { block = "StatPassive", atk = 200, per = "faceUpType", monsterType = "Insect" },
                    new EffectSpec { block = "AttackNeedsTribute" },
                    new EffectSpec { block = "OweToken", trigger = "killedInBattle" },
                    new EffectSpec { block = "SummonToken", mode = "owed", name = "Brass Sprite", atk = 100, def = 100, monsterType = "Insect", attribute = "EARTH", optional = true, trigger = "ownEndPhase" },
                },
            },
        };

        public static Card Make(string code, int level = 4, int attack = 1000, int defense = 1000, string type = null) =>
            Step0Cards.Build(code, All[code], level, attack, defense, type);
    }
}
