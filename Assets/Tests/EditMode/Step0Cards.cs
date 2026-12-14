using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.Engine.Tests
{
    // The effect settings of the 33 "step 0" cards, keyed by image code. They are the same as in cards.json:
    // Step0CardDataTests (dotnet test only) compares every entry with the file, so a changed card in the data fails a test here.
    public static class Step0Cards
    {
        public sealed class Def
        {
            public string Name;
            public CardKind Kind;   // Monster = a monster card
            public EffectSpec[] Specs;
        }

        private static EffectSpec Life(string side, string mode, int amount, string per = null, int costTribute = 0) =>
            new EffectSpec { block = "ChangeLife", side = side, mode = mode, amount = amount, per = per, costTribute = costTribute };
        private static EffectSpec[] One(EffectSpec spec) => new[] { spec };
        private static readonly EffectSpec[] Direct = { new EffectSpec { block = "DirectAttack" } };

        public static readonly Dictionary<string, Def> All = new Dictionary<string, Def>
        {
            ["TC005"] = new Def { Name = "Quiet Keeper", Kind = CardKind.Spell, Specs = One(Life("you", "gain", 500)) },
            ["TC015"] = new Def { Name = "Crimson Crane", Kind = CardKind.Spell, Specs = One(Life("you", "gain", 600)) },
            ["TC098"] = new Def { Name = "Slate Lantern", Kind = CardKind.Spell, Specs = One(Life("you", "gain", 400)) },
            ["TC101"] = new Def { Name = "Ashen Totem", Kind = CardKind.Spell, Specs = One(Life("you", "gain", 800)) },
            ["TC092"] = new Def { Name = "Jade Herald", Kind = CardKind.Spell, Specs = One(Life("you", "gain", 1000)) },
            ["TC006"] = new Def { Name = "Cinder Totem", Kind = CardKind.Spell, Specs = One(Life("opponent", "damage", 200)) },
            ["TC007"] = new Def { Name = "Silver Golem", Kind = CardKind.Spell, Specs = One(Life("opponent", "damage", 500)) },
            ["TC016"] = new Def { Name = "Frost Crane", Kind = CardKind.Spell, Specs = One(Life("opponent", "damage", 600)) },
            ["TC050"] = new Def { Name = "Umber Wisp", Kind = CardKind.Spell, Specs = new[] { Life("opponent", "damage", 1000), Life("you", "damage", 500) } },
            ["TC055"] = new Def
            {
                Name = "Slate Wisp", Kind = CardKind.Spell,
                Specs = new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1 }, Life("opponent", "gain", 1000) },
            },
            ["TC024"] = new Def { Name = "Gilded Sprite", Kind = CardKind.Trap, Specs = One(new EffectSpec { block = "DrawCards", side = "you", amount = 1 }) },
            ["TC068"] = new Def { Name = "Willow Crane", Kind = CardKind.Trap, Specs = One(Life("you", "gain", 300, "monsterOnField")) },
            ["TC039"] = new Def { Name = "Night Beacon", Kind = CardKind.Monster, Specs = Direct },
            ["TC040"] = new Def { Name = "Cobalt Sprite", Kind = CardKind.Monster, Specs = Direct },
            ["TC041"] = new Def { Name = "Amber Keeper", Kind = CardKind.Monster, Specs = Direct },
            ["TC042"] = new Def { Name = "Iron Sprite", Kind = CardKind.Monster, Specs = Direct },
            ["TC044"] = new Def { Name = "Pale Keeper", Kind = CardKind.Monster, Specs = Direct },
            ["TC045"] = new Def { Name = "Lunar Keeper", Kind = CardKind.Monster, Specs = Direct },
            ["TC023"] = new Def { Name = "Copper Lantern", Kind = CardKind.Monster, Specs = One(Life("opponent", "damage", 1200, costTribute: 2)) },
            ["TC049"] = new Def { Name = "Lunar Warden", Kind = CardKind.Monster, Specs = One(Life("opponent", "damage", 0, "halfTributeAtk", 1)) },
            ["TC051"] = new Def { Name = "Frost Warden", Kind = CardKind.Monster, Specs = One(Life("opponent", "damage", 500, costTribute: 1)) },
            ["TC065"] = new Def { Name = "Iron Wisp", Kind = CardKind.Spell, Specs = One(new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1, requiresName = "Ashen Herald" }) },
            ["TC093"] = new Def
            {
                Name = "Willow Wisp", Kind = CardKind.Trap,
                Specs = new[] { new EffectSpec { block = "DestroyMonsters", side = "you", count = 2 }, new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 } },
            },
            ["TC100"] = new Def { Name = "Amber Crane", Kind = CardKind.Spell, Specs = One(new EffectSpec { block = "DestroyMonsters", side = "all", faceUp = true, monsterType = "Fiend" }) },
            ["TC087"] = new Def { Name = "Opal Golem", Kind = CardKind.Spell, Specs = One(new EffectSpec { block = "DestroySpellTrap", side = "opponent", kind = "any" }) },
            ["TC097"] = new Def { Name = "Thorn Keeper", Kind = CardKind.Spell, Specs = One(new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "trap", count = 1, faceUp = true }) },
            ["TC031"] = new Def
            {
                Name = "Hollow Totem", Kind = CardKind.Spell,
                Specs = new[] { new EffectSpec { block = "DestroySpellTrap", side = "opponent", kind = "any", count = 1, mode = "return" }, new EffectSpec { block = "CannotBeNegated" } },
            },
            ["TC047"] = new Def { Name = "Azure Totem", Kind = CardKind.Spell, Specs = One(new EffectSpec { block = "DiscardMonsters", count = 3 }) },
            ["TC056"] = new Def
            {
                Name = "Ember Crane", Kind = CardKind.Spell,
                Specs = new[] { new EffectSpec { block = "DestroyMonsters", side = "all", costDiscard = 5 }, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any" } },
            },
            ["TC057"] = new Def
            {
                Name = "Iron Herald", Kind = CardKind.Spell,
                Specs = new[]
                {
                    new EffectSpec { block = "ChooseOpponentSeat" },
                    new EffectSpec { block = "DiscardFromOpponent", mode = "random", costLife = 1000 },
                    new EffectSpec { block = "DiscardFromOpponent", mode = "chosen" },
                },
            },
            ["TC107"] = new Def { Name = "Night Crane", Kind = CardKind.Spell, Specs = One(new EffectSpec { block = "SearchDeck", name = "Frost Keeper" }) },
            ["TC076"] = new Def
            {
                Name = "Ashen Sprite", Kind = CardKind.Spell,
                Specs = One(new EffectSpec { block = "SummonFromDeck", monsterType = "Insect", levelFromCost = true, levelOffset = 1, costTribute = 1 }),
            },
            ["TC112"] = new Def { Name = "Ember Harrier", Kind = CardKind.Spell, Specs = One(new EffectSpec { block = "RevealFaceDown", side = "opponent", costLife = 1000 }) },
        };

        // The card as CardFactory builds it (stats only matter for monsters). Fails the test when a block does not build.
        public static Card Make(string code, int level = 4, int attack = 1000, int defense = 1000, string type = null) =>
            Build(code, All[code], level, attack, defense, type);

        public static Card Build(string code, Def def, int level, int attack, int defense, string type)
        {
            Card card;
            if (def.Kind == CardKind.Monster)
            {
                card = new Card(def.Name, level, attack, defense) { MonsterType = type, IsEffectMonster = true };
                Assert.IsTrue(EffectRegistry.ApplyTraits(card, def.Specs), def.Name + " does not build.");
                var effectSpecs = def.Specs.Where(spec => !EffectRegistry.IsTrait(spec)).ToList();
                if (effectSpecs.Count > 0) card.Effect = EffectRegistry.Create(effectSpecs);
            }
            else
            {
                var activation = def.Specs.Where(spec => !EffectRegistry.IsTrigger(spec) && !EffectRegistry.IsTrait(spec)).ToList();
                card = new Card(def.Name, EffectRegistry.Create(activation), def.Kind);
                Assert.IsTrue(EffectRegistry.ApplyTraits(card, def.Specs.Where(spec => EffectRegistry.IsTrigger(spec) || EffectRegistry.IsTrait(spec))), def.Name + " does not build.");
            }
            card.Code = code;
            return card;
        }
    }
}
