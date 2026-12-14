using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DuelChaos.Engine.Tests
{
    // The effect settings of the cards fixed in the 2026-11-20/21 card-text passes (Docs/rules.md), keyed by
    // image code. They are the same as in cards.json: Step0CardDataTests (dotnet test only) compares every entry with the file.
    public static class OfficialTextCards
    {
        public static readonly Dictionary<string, Step0Cards.Def> All = new Dictionary<string, Step0Cards.Def>
        {
            ["TC060"] = new Step0Cards.Def { Name = "Gilded Harrier", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "SearchDeck", mode = "ritualMonster", optional = true, trigger = "normalSummoned" } } },
            ["TC022"] = new Step0Cards.Def { Name = "Hollow Warden", Kind = CardKind.Spell, Specs = new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1, optional = true, trigger = "summonedFromGraveyard" } } },
            ["TC099"] = new Step0Cards.Def { Name = "Rust Warden", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "PayToReturnToDeck", trigger = "sentToGraveyardAnywhere" } } },
            ["TC061"] = new Step0Cards.Def { Name = "Thorn Crane", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, trigger = "sentByBattle" }, new EffectSpec { block = "SummonSameName", trigger = "sentByBattle" } } },
            ["TC105"] = new Step0Cards.Def { Name = "Cinder Lantern", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "FusionMonster", name = "Mossy Lantern|Brass Lantern" }, new EffectSpec { block = "DirectAttackIfOnlyAttributes", attribute = "EARTH|WATER|FIRE" } } },
            ["TC109"] = new Step0Cards.Def { Name = "Pale Warden", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "FusionMonster", name = "Rust Crane|Umber Lantern" }, new EffectSpec { block = "SummonNamedFromGraveyard", name = "Umber Lantern|Rust Crane", optional = true, trigger = "destroyed" } } },
            ["TC028"] = new Step0Cards.Def { Name = "Cinder Wisp", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "FusionMonster", name = "Lunar Badger|Silver Mantle" }, new EffectSpec { block = "DestroyMonsters", side = "you", mode2 = "exceptSelf", trigger = "summoned" }, new EffectSpec { block = "LastingRule", mode = "noSummons" } } },
            ["TC059"] = new Step0Cards.Def { Name = "Opal Wisp", Kind = CardKind.Spell, Specs = new[] { new EffectSpec { block = "DoNothing", costLife = 1000 }, new EffectSpec { block = "LastingRule", mode = "opalWisp" } } },
            ["TC113"] = new Step0Cards.Def { Name = "Cobalt Herald", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "TakeControl", mode = "untilYourEnd", monsterType = "Machine", trigger = "flip" }, new EffectSpec { block = "ReduceStats", amount = 500, trigger = "sentByBattle" } } },
            ["TC029"] = new Step0Cards.Def { Name = "Slate Keeper", Kind = CardKind.Trap, Specs = new[] { new EffectSpec { block = "NegatesFlipEffects" } } },
            ["TC018"] = new Step0Cards.Def { Name = "Umber Mantle", Kind = CardKind.Spell, Specs = new[] { new EffectSpec { block = "SelectSpell" }, new EffectSpec { block = "DispelBurn", amount = 500, trigger = "anyStandby" } } },
            ["TC091"] = new Step0Cards.Def { Name = "Lunar Beacon", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500, trigger = "anyNormalSummon" } } },
            ["TC021"] = new Step0Cards.Def { Name = "Frost Sprite", Kind = CardKind.Spell, Specs = new[] { new EffectSpec { block = "SummonToken", name = "Umber Harrier", atk = 500, def = 500, monsterType = "Aqua", attribute = "WATER", trigger = "yourStandby" }, new EffectSpec { block = "LastingRule", mode = "controllerCannotSummon" } } },
            ["TC070"] = new Step0Cards.Def { Name = "Ember Wisp", Kind = CardKind.Trap, Specs = new[] { new EffectSpec { block = "ChooseType" }, new EffectSpec { block = "LastingRule", mode = "typeCannotAttackAny" }, new EffectSpec { block = "UpkeepTributeCard", trigger = "yourStandby" } } },
            ["TC096"] = new Step0Cards.Def { Name = "Mossy Herald", Kind = CardKind.Trap, Specs = new[] { new EffectSpec { block = "SwitchTypeToDefense", monsterType = "Dragon" }, new EffectSpec { block = "LastingRule", mode = "keepInDefense", monsterType = "Dragon" } } },
            ["TC089"] = new Step0Cards.Def { Name = "Slate Sprite", Kind = CardKind.Monster, Specs = new[] { new EffectSpec { block = "ShieldsFromTargets", monsterType = "Dragon" } } },
            ["TC078"] = new Step0Cards.Def { Name = "Azure Wisp", Kind = CardKind.Trap, Specs = new[] { new EffectSpec { block = "DiscardSpellsForDamage", amount = 500 }, new EffectSpec { block = "Reusable" } } },
        };

        // Cards that stay on the field after they resolve (a Continuous Spell / Trap in CardFactory).
        private static readonly HashSet<string> ContinuousCodes = new HashSet<string>
        {
            "TC022", "TC069", "TC059", "TC029", "TC018", "TC021", "TC070", "TC096", "TC054", "TC020", "TC030", "TC078", "TC085"
        };

        // The card as CardFactory builds it: its settings, its window and whether it stays on the field.
        public static Card Make(string code, int level = 4, int attack = 1000, int defense = 1000, string type = "Warrior", string attribute = null)
        {
            var def = All[code];
            var card = Step0Cards.Build(code, def, level, attack, defense, type);
            if (attribute != null) card.Attribute = attribute;
            card.ActivationWindow = CardTrigger.ParseWindow(def.Specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = def.Specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            card.AlsoInChain = def.Specs.Any(s => s.alsoInChain);
            card.Continuous = ContinuousCodes.Contains(code);
            Assert.IsNotNull(card.Effect ?? (object)card.Triggers.FirstOrDefault() ?? def.Specs.FirstOrDefault(), def.Name + " has no effect.");
            return card;
        }
    }
}
