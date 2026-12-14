using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DuelChaos.Tests.Support;

namespace DuelChaos.Engine.Tests
{
    public class CardValidatorTests
    {
        private static CardData Monster(string code = "X01", string kind = "Normal", params EffectSpec[] effects) => new CardData
        {
            image_code = code, name = "Name " + code, description = "Text.", effects = effects,
            stats = new CardStats { category = "Monster", card_type = "Warrior / " + kind, monster_kind = kind, monster_type = "Warrior", attribute = "EARTH", level = 4, atk = 1000, def = 1000 },
        };

        private static CardData Spell(string cardType = "Spell (Normal)", params EffectSpec[] effects) => new CardData
        {
            image_code = "X02", name = "Spell X", description = "Text.", effects = effects,
            stats = new CardStats { category = cardType.StartsWith("Trap") ? "Trap" : "Spell", card_type = cardType },
        };

        private static string Problems(params CardData[] cards) => string.Join("\n", CardValidator.Validate(cards));

        [Test]
        public void TheShippedCardsHaveNoProblem() => Assert.That(CardValidator.Validate(SampleCards.All), Is.Empty);

        [Test]
        public void TheShippedSetIsFortyCards()
        {
            Assert.AreEqual(40, SampleCards.All.Length);
            var kinds = SampleCards.All.GroupBy(c => c.stats.category == "Monster" ? c.stats.monster_kind : c.stats.category).ToDictionary(g => g.Key, g => g.Count());
            CollectionAssert.AreEquivalent(new Dictionary<string, int> { ["Normal"] = 16, ["Effect"] = 8, ["Spell"] = 8, ["Trap"] = 6, ["Fusion"] = 2 }, kinds);
        }

        [Test]
        public void EveryShippedCardIsBuilt()
        {
            foreach (var code in SampleCards.Codes)
            {
                var card = SampleCards.Make(code);
                Assert.That(card.EffectStatus, Is.EqualTo(EffectStatus.None).Or.EqualTo(EffectStatus.Real), code);
            }
        }

        [Test]
        public void AGoodCardPasses() => Assert.AreEqual("", Problems(Monster()));

        [Test]
        public void ACodeUsedTwiceIsReported() => StringAssert.Contains("used twice", Problems(Monster(), Monster()));

        [Test]
        public void ANameUsedTwiceIsReported()
        {
            var second = Monster("X09");
            second.name = Monster().name;
            StringAssert.Contains("name", Problems(Monster(), second));
        }

        [Test]
        public void AnUnknownBlockIsReported() => StringAssert.Contains("NoSuchBlock", Problems(Spell("Spell (Normal)", new EffectSpec { block = "NoSuchBlock" })));

        [Test]
        public void AnUnknownTriggerWordIsReported() =>
            StringAssert.Contains("sometime", Problems(Monster(kind: "Effect", effects: new EffectSpec { block = "DrawCards", amount = 1, trigger = "sometime" })));

        [Test]
        public void AnUnknownWindowWordIsReported() =>
            StringAssert.Contains("whenever", Problems(Spell("Trap (Normal)", new EffectSpec { block = "NegateAttack", window = "whenever" })));

        [Test]
        public void ASpellWithNoEffectIsReported() => StringAssert.Contains("no effect", Problems(Spell()));

        [Test]
        public void AnEffectMonsterWithNoEffectIsReported() => StringAssert.Contains("no effect", Problems(Monster(kind: "Effect")));

        [Test]
        public void AnUnknownSpellSubtypeIsReported() => StringAssert.Contains("card_type", Problems(Spell("Spell (Odd)", new EffectSpec { block = "DrawCards", amount = 1 })));

        [Test]
        public void AFusionMaterialThatIsNoCardIsReported() =>
            StringAssert.Contains("Nobody", Problems(Monster(kind: "Fusion", effects: new EffectSpec { block = "FusionMonster", name = "Nobody|Name X01" }), Monster("X03")));

        [Test]
        public void ABadLevelOrAttributeIsReported()
        {
            var card = Monster();
            card.stats.level = 0;
            card.stats.attribute = "STONE";
            string problems = Problems(card);
            StringAssert.Contains("level", problems);
            StringAssert.Contains("attribute", problems);
        }
    }
}
