using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DuelChaos.Tests.Support;

namespace DuelChaos.Engine.Tests
{
    // What every shipped card is meant to be, written a second time: a change in cards.json that was not meant fails here.
    public class CardDataFixtureTests
    {
        // name | card_type | level atk def attribute (monsters)
        private static readonly Dictionary<string, string> Faces = new Dictionary<string, string>
        {
            ["N01"] = "Light Fairy 1|Fairy / Normal|1 300 200 LIGHT",
            ["N02"] = "Dark Fiend 2|Fiend / Normal|2 700 500 DARK",
            ["N03"] = "Water Aqua 2|Aqua / Normal|2 600 900 WATER",
            ["N04"] = "Earth Warrior 3|Warrior / Normal|3 1200 900 EARTH",
            ["N05"] = "Fire Pyro 3|Pyro / Normal|3 1300 700 FIRE",
            ["N06"] = "Wind Winged Beast 3|Winged Beast / Normal|3 1100 1000 WIND",
            ["N07"] = "Earth Rock 3|Rock / Normal|3 800 1900 EARTH",
            ["N08"] = "Water Fish 4|Fish / Normal|4 1700 900 WATER",
            ["N09"] = "Dark Spellcaster 4|Spellcaster / Normal|4 1600 1200 DARK",
            ["N10"] = "Earth Beast 4|Beast / Normal|4 1800 1000 EARTH",
            ["N11"] = "Light Machine 4|Machine / Normal|4 1400 1600 LIGHT",
            ["N12"] = "Wind Dragon 4|Dragon / Normal|4 1500 1300 WIND",
            ["N13"] = "Fire Dinosaur 5|Dinosaur / Normal|5 2100 1400 FIRE",
            ["N14"] = "Light Warrior 6|Warrior / Normal|6 2300 1700 LIGHT",
            ["N15"] = "Dark Dragon 7|Dragon / Normal|7 2500 2000 DARK",
            ["N16"] = "Earth Rock 8|Rock / Normal|8 2700 2500 EARTH",
            ["E01"] = "Flip Draw Scout|Warrior / Effect|2 500 1200 LIGHT",
            ["E02"] = "Flip Return Scout|Winged Beast / Effect|3 700 1300 WIND",
            ["E03"] = "Flip Breaker|Rock / Effect|3 900 1100 EARTH",
            ["E04"] = "Parting Flame|Pyro / Effect|3 1200 600 FIRE",
            ["E05"] = "Beacon Keeper|Spellcaster / Effect|3 1000 800 LIGHT",
            ["E06"] = "Direct Scout|Machine / Effect|3 900 700 WIND",
            ["E07"] = "Lance Rider|Warrior / Effect|4 1600 1000 EARTH",
            ["E08"] = "Spring Healer|Fairy / Effect|2 400 1000 WATER",
            ["S01"] = "Draw Two|Spell (Normal)|",
            ["S02"] = "Direct Burn|Spell (Normal)|",
            ["S03"] = "Remove Monster|Spell (Normal)|",
            ["S04"] = "Clear Backrow|Spell (Quick-Play)|",
            ["S05"] = "Recall|Spell (Normal)|",
            ["S06"] = "Plain Blade|Spell (Equip)|",
            ["S07"] = "Wild Ground|Spell (Field)|",
            ["S08"] = "Merge|Spell (Normal)|",
            ["T01"] = "Halt|Trap (Counter)|",
            ["T02"] = "Summon Snare|Trap (Normal)|",
            ["T03"] = "Guard Veil|Trap (Normal)|",
            ["T04"] = "Spell Block|Trap (Counter)|",
            ["T05"] = "Rally|Trap (Normal)|",
            ["T06"] = "Tethered Return|Trap (Continuous)|",
            ["F01"] = "Merged Knight|Warrior / Fusion|6 2400 1800 EARTH",
            ["F02"] = "Merged Drake|Dragon / Fusion|6 2300 2000 WIND",
        };

        private static EffectSpec E(string block) => new EffectSpec { block = block };

        // The settings of every card that has some (a Normal monster has none).
        private static readonly Dictionary<string, EffectSpec> Effects = new Dictionary<string, EffectSpec>
        {
            ["E01"] = new EffectSpec { block = "DrawCards", side = "you", amount = 1, trigger = "flip" },
            ["E02"] = new EffectSpec { block = "ReturnToHand", side = "all", count = 1, trigger = "flip" },
            ["E03"] = new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", count = 1, trigger = "flip" },
            ["E04"] = new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, trigger = "sentByBattle" },
            ["E05"] = new EffectSpec { block = "SearchDeck", kind = "spell", trigger = "sentToGraveyard" },
            ["E06"] = E("DirectAttack"),
            ["E07"] = E("PiercingAttacker"),
            ["E08"] = new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 300, trigger = "yourStandby" },
            ["S01"] = new EffectSpec { block = "DrawCards", side = "you", amount = 2 },
            ["S02"] = new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 800 },
            ["S03"] = new EffectSpec { block = "DestroyMonsters", side = "all", count = 1, faceUp = true },
            ["S04"] = new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", count = 1 },
            ["S05"] = new EffectSpec { block = "SummonFromGraveyard", side = "you", mode = "choose" },
            ["S06"] = new EffectSpec { block = "Equip", atk = 500 },
            ["S07"] = new EffectSpec { block = "FieldAura", atk = 200, def = 200, monsterTypes = "Beast|Warrior" },
            ["S08"] = E("FusionSummon"),
            ["T01"] = new EffectSpec { block = "NegateAttack", window = "attackDeclared", windowSeat = "foe" },
            ["T02"] = new EffectSpec { block = "DestroySummoned", amount = 1200, window = "summoned", windowSeat = "foe" },
            ["T03"] = new EffectSpec { block = "NoBattleDamage", window = "attackDeclared", windowSeat = "foe" },
            ["T04"] = new EffectSpec { block = "NegateSpell", costDiscard = 1 },
            ["T05"] = new EffectSpec { block = "BoostAtk", amount = 500, window = "attackDeclared" },
            ["T06"] = E("ReviveWithLink"),
            ["F01"] = new EffectSpec { block = "FusionMonster", name = "Earth Warrior 3|Fire Pyro 3" },
            ["F02"] = new EffectSpec { block = "FusionMonster", name = "Wind Winged Beast 3|Wind Dragon 4" },
        };

        // Every setting that is set, as text: all public fields, so a new field of EffectSpec is compared too.
        private static string Text(EffectSpec spec) => string.Join(" ", typeof(EffectSpec).GetFields()
            .Select(field => (field.Name, value: field.GetValue(spec)))
            .Where(f => f.value != null && !f.value.Equals("") && !f.value.Equals(0) && !f.value.Equals(false))
            .OrderBy(f => f.Name, System.StringComparer.Ordinal)
            .Select(f => $"{f.Name}={f.value}"));

        [Test]
        public void EveryFixtureEqualsItsEntryInCardsJson()
        {
            CollectionAssert.AreEquivalent(Faces.Keys, SampleCards.Codes, "every card of the file has a fixture, and every fixture a card");
            foreach (var card in SampleCards.All)
            {
                var s = card.stats;
                string face = $"{card.name}|{s.card_type}|" + (s.category == "Monster" ? $"{s.level} {s.atk} {s.def} {s.attribute}" : "");
                Assert.AreEqual(Faces[card.image_code], face, card.image_code);
                var expected = Effects.TryGetValue(card.image_code, out var spec) ? new[] { Text(spec) } : new string[0];
                CollectionAssert.AreEqual(expected, (card.effects ?? new EffectSpec[0]).Select(Text).ToArray(), card.image_code + " " + card.name + ": effects differ from cards.json");
            }
        }
    }
}
