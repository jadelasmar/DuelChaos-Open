using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine.Tests
{
    // The effect settings of the Stop 7 cards, keyed by image code. They are the same as in cards.json:
    // Step0CardDataTests (dotnet test only) compares every entry with the file.
    public static class Stop7Cards
    {
        private static EffectSpec[] Specs(params EffectSpec[] specs) => specs;

        public static readonly Dictionary<string, Step0Cards.Def> All = new Dictionary<string, Step0Cards.Def>
        {
            ["TC082"] = new Step0Cards.Def { Name = "Hollow Herald", Kind = CardKind.Monster, Specs = Specs(new EffectSpec { block = "UnaffectedBySpells", name = "Cobalt Wisp" }) },
            ["TC079"] = new Step0Cards.Def { Name = "Copper Wisp", Kind = CardKind.Monster, Specs = Specs(
                new EffectSpec { block = "UnaffectedBySpells", name = "Cobalt Wisp" }, new EffectSpec { block = "Unattackable", name = "Cobalt Wisp" }) },
            ["TC089"] = new Step0Cards.Def { Name = "Slate Sprite", Kind = CardKind.Monster, Specs = Specs(new EffectSpec { block = "ShieldsFromTargets", monsterType = "Dragon" }) },
        };

        // A card built the way CardFactory builds it. Tailor is one of QuickPlayCodes: a Quick-Play Spell, not Continuous.
        public static Card Make(string code)
        {
            var def = All[code];
            if (def.Kind == CardKind.Monster) return Step0Cards.Build(code, def, 4, 1000, 1000, code == "TC089" ? "Spellcaster" : "Warrior");
            var card = new Card(def.Name, EffectRegistry.Create(def.Specs), def.Kind) { Code = code };
            NUnit.Framework.Assert.IsTrue(EffectRegistry.ApplyTraits(card, def.Specs.Where(spec => EffectRegistry.IsTrigger(spec) || EffectRegistry.IsTrait(spec))), def.Name + " does not build.");
            return card;
        }
    }
}
